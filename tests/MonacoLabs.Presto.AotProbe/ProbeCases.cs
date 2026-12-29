using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.SceneGraph;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.DevTools;
using MonacoLabs.Presto.Draggables;
using MonacoLabs.Presto.Lottie;
using MonacoLabs.Presto.Platform;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Rendering.Skia;
using MonacoLabs.Presto.Shaders;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.AotProbe;

internal static partial class Program
{
    private static void AnimatableSet()
    {
        var box = new Border();
        Show(box);
        var animatable = box.CreateAnimatable(new() { ["Opacity"] = 100 });

        animatable.Set("Opacity", .25);
        Advance(200);

        Check(box.Opacity == .25, $"the opacity stopped at {box.Opacity}");
    }

    private static void SyncTimer()
    {
        var timer = Presto.CreateTimer(new() { Duration = 100 });
        var timeline = Presto.CreateTimeline(new()).Sync(timer);

        Advance(200);

        Check(timeline.Completed && timer.CurrentTime == 100, $"the synced timer stopped at {timer.CurrentTime}");
    }

    private static void SyncAnimation()
    {
        var box = new Border();
        var animation = box.Animate(new() { ["Width"] = 50, Duration = 100 });
        var timeline = Presto.CreateTimeline(new()).Sync(animation);

        Advance(200);

        Check(timeline.Completed && box.Width == 50, $"the synced animation stopped at {box.Width}");
    }

    private static void CompositorAnimation()
    {
        var bar = new Border { Background = Brushes.Red, Width = 40, Height = 20 };
        var window = Show(new Canvas { Children = { bar } }, 100, 100);

        var animation = bar.AnimateOnCompositor(new() { ["X"] = 60, Duration = 200, Ease = "linear" });
        Advance(300);

        Check(animation.Completed && MovedOnScreen(window), "the bar never moved 60 to the right");
    }

    private static bool MovedOnScreen(Window window, int from = 10, int to = 70)
    {
        // The render thread reads its own clock, so the move on screen takes real time.
        for (var i = 0; i < 60 && At(window, to, 10) != Colors.Red; i++)
        {
            Thread.Sleep(16);
            Render();
        }
        return At(window, from, 10) == Colors.White && At(window, to, 10) == Colors.Red;
    }

    private static void CompositorTrigger()
    {
        var bar = new Border { Background = Brushes.Red, Width = 40, Height = 20 };
        Animate.SetOnAttached(bar, Presto.Build().X(60).Duration(200).Ease("linear"));
        var panel = new Canvas { Children = { bar } };
        PrestoAvalonia.SetThread(panel, AnimationThread.Compositor);
        var window = Show(panel, 100, 100);
        PrestoAvalonia.WarmUpCompositor(window);
        Advance(300);

        Check(bar.RenderTransform == null && MovedOnScreen(window), "the trigger never moved the bar 60 to the right on the render thread");
    }

    private static void CompositorGhost()
    {
        var bar = new Border { Background = Brushes.Red, Width = 40, Height = 20 };
        Presence.SetExit(bar, Presto.Build().X(60).Duration(200).Ease("linear"));
        var panel = new Canvas { Children = { bar } };
        PrestoAvalonia.SetThread(panel, AnimationThread.Compositor);
        var window = Show(panel, 100, 100);

        panel.Children.Remove(bar);
        // The engine stands still here, so only the render thread can move the ghost.
        var moved = MovedOnScreen(window);
        Advance(300);

        Check(moved && Count(window, Colors.Red) == 0, $"the ghost {(moved ? "never left the overlay" : "never moved 60 to the right on the render thread")}");
    }

    private static void CompositorState()
    {
        var bar = new Border { Background = Brushes.Red, Width = 40, Height = 20 };
        Motion.SetStates(bar, [new MotionState { When = "Open", Motion = Presto.Build().X(60).Duration(200).Ease("linear") }]);
        var panel = new Canvas { Children = { bar } };
        PrestoAvalonia.SetThread(panel, AnimationThread.Compositor);
        var window = Show(panel, 100, 100);

        Motion.SetState(bar, "Open");
        Advance(300);
        var moved = bar.RenderTransform == null && MovedOnScreen(window);
        Motion.SetState(bar, null);
        Advance(300);

        Check(moved && MovedOnScreen(window, from: 70, to: 10), $"the state {(moved ? "never returned the bar" : "never moved the bar 60 to the right on the render thread")}");
    }

    private static void ThreadMove()
    {
        var bar = new Border { Background = Brushes.Red, Width = 40, Height = 20 };
        Presence.SetArrive(bar, Presto.Build().X(60).Background("#ff0000", from: "#0000ff").Duration(400).Ease("linear"));
        // The shadow keeps the state on the UI thread, which the entrance has to join.
        Motion.SetStates(bar, [new MotionState { When = ".on", Motion = Presto.Build().Rotate(360).ShadowBlur(0).Duration(200).Ease("linear") }]);
        var panel = new Canvas { Children = { bar } };
        PrestoAvalonia.SetThread(panel, AnimationThread.PreferCompositor);
        var window = Show(panel, 100, 100);
        Advance(100);
        var rendered = bar.RenderTransform == null;

        bar.Classes.Add("on");
        var moved = Presto.GetAnimations(bar, "X").Count == 1 && ElementComposition.GetElementVisual(bar)!.Translation == default;
        Advance(500);

        Check(rendered && moved && MovedOnScreen(window), $"the entrance {(moved ? "never moved the bar 60 to the right" : "did not leave the render thread")}");
    }

    private static void ExitOnHide()
    {
        var bar = new Border { Background = Brushes.Red, Width = 40, Height = 20 };
        Presence.SetExit(bar, Presto.Build().X(60).Duration(200).Ease("linear"));
        var panel = new Canvas { Children = { bar } };
        Presence.SetExitOnHide(panel, true);
        Show(panel, 100, 100);

        panel.IsVisible = false;
        Advance(100);
        var moving = Presto.Get(bar, "X") is > 0d and < 60d && panel.IsVisible;
        Advance(200);

        Check(moving && !panel.IsVisible, $"the panel {(moving ? "never hid after the exit" : "did not wait for the exit inside it")}");
    }

    private static void SheetRefusal()
    {
        var content = new Border { Width = 40, Height = 20 };
        var anchor = new Button { Width = 40, Height = 20 };
        var sheet = new Sheet { Content = content, Anchor = anchor, Presentation = SheetPresentation.Anchored };
        var (refuse, asked) = (true, 0);
        sheet.Dismissing += (_, args) =>
        {
            asked++;
            args.Cancel = refuse;
        };
        var window = Show(new Panel { Children = { anchor, sheet } }, 200, 200);

        sheet.IsOpen = true;
        Advance(400);
        PressOutside();
        var refused = asked == 1 && sheet.IsOpen && content.IsAttachedToVisualTree();
        refuse = false;
        PressOutside();

        Check(refused && asked == 2 && !sheet.IsOpen, $"the anchored sheet {(refused ? "never closed" : "did not refuse a press outside it")}");

        void PressOutside()
        {
            window.MouseDown(new Point(190, 190), MouseButton.Left);
            window.MouseUp(new Point(190, 190), MouseButton.Left);
            Advance(400);
        }
    }

    private static void CompositorRecolor()
    {
        var bar = new Border { Background = Brushes.Red, Width = 40, Height = 20 };
        Show(new Canvas { Children = { bar } }, 100, 100);

        var animation = bar.AnimateOnCompositor(new() { ["Background"] = "#0000ff", Duration = 200, Ease = "linear" });
        Advance(300);

        Check(animation.Completed && bar.Background is SolidColorBrush { Color: var color } && color == Colors.Blue, $"the background ended as {bar.Background}");
    }

    private static void LayoutTransition()
    {
        var spacer = new Border { Height = 10 };
        var bar = new Border { Background = Brushes.Red, Width = 40, Height = 20 };
        Show(new StackPanel { Children = { spacer, bar } });
        var transition = bar.AnimateLayout(200, Eases.None);

        spacer.Height += 40;
        Render();
        Advance(100);
        var halfway = transition.Progress;
        Advance(200);

        Check(halfway is > 0 and < 1 && transition.Completed, $"the layout transition was at {halfway} halfway");
    }

    private static void ConnectorLine()
    {
        var from = new Border { Width = 40, Height = 20 };
        var to = new Border { Width = 40, Height = 20 };
        Canvas.SetLeft(to, 140);
        var connector = new Connector { From = from, To = to, Stroke = Brushes.Lime, StrokeThickness = 4, PulseColor = Colors.Red };
        var window = Show(new Canvas { Children = { from, to, connector } });

        connector.Animate(new() { ["Draw"] = TweenValue.FromTo("0 0", "0 1"), Duration = 100 });
        Render();
        var hidden = Count(window, Colors.Lime) == 0;
        Advance(200);
        Check(hidden && At(window, 90, 10) == Colors.Lime, "the line did not draw itself on");

        _ = to.AnimateLayout(200, Eases.None);
        Canvas.SetTop(to, 100);
        Render();
        Advance(300);
        Check(At(window, 90, 60) == Colors.Lime, "the line did not follow the end it is attached to");

        var unlit = Count(window, Colors.Lime);
        var landed = connector.Pulse(duration: 200).Then();
        Advance(112);
        var lit = Count(window, Colors.Lime) < unlit;
        Advance(200);
        Check(lit && Count(window, Colors.Lime) == unlit && landed.IsCompletedSuccessfully, "the pulse did not light the line and land");
    }

    private static void GlassPanels()
    {
        var look = new Glass { Width = 40, Height = 40, Rim = 0 };
        var beside = new Glass { Width = 40, Height = 40, Rim = 0, Tint = Colors.Lime };
        var own = new Glass
        {
            Width = 40, Height = 40,
            ShaderEffect = new ShaderEffect(ShaderProgram.Shader("uniform shader content; half4 main(float2 p) { return content.eval(p).bgra; }")),
        };
        var frosted = new Glass { Width = 40, Height = 40, Frost = 12, Tint = Colors.Transparent };
        var red = new Border { Width = 20, Height = 40, Background = Brushes.Red };
        // The mask opens a layer, so this glass draws its fallback.
        var layer = new Canvas { Width = 40, Height = 40, Background = Brushes.Blue, OpacityMask = Brushes.Black, Children = { red, frosted } };
        Canvas.SetLeft(beside, 52);
        Canvas.SetLeft(own, 120);
        Canvas.SetTop(layer, 100);
        var group = new GlassGroup { MergeDistance = 0, Child = new Canvas { Width = 200, Height = 100, Children = { look, beside, own } } };
        var window = Show(new Canvas { Background = Brushes.Red, Children = { group, layer } });
        var gap = At(window, 46, 20);

        look.Animate(new()
        {
            ["Thickness"] = 10, ["Bevel"] = 8, ["Dispersion"] = .5, ["Frost"] = 6, ["LightAngle"] = 45, ["Tint"] = TweenValue.Of(Colors.Lime), Duration = 100,
        });
        group.Animate(new() { ["MergeDistance"] = 32, Duration = 100 });
        Advance(200);

        Check((look.Thickness, look.Bevel, look.Dispersion, look.Frost, look.LightAngle, look.Tint, group.MergeDistance) == (10, 8, .5, 6, 45, Colors.Lime, 32),
            "the look did not animate to its end values");
        Check(gap == Colors.Red && At(window, 46, 20) == Colors.Lime && At(window, 20, 20) == Colors.Lime,
            $"the gap between the panels went from {gap} to {At(window, 46, 20)}, beside a panel of {At(window, 20, 20)}");
        Check(At(window, 140, 20) == Colors.Blue, $"the shader effect drew {At(window, 140, 20)} over red");
        Check(At(window, 17, 120).B > 10, $"the layer under the frosted panel is not blurred: {At(window, 17, 120)}");
    }

    private static void ConnectedHandoff()
    {
        var host = new ContentControl { Content = new Canvas { Children = { Ring(ConnectedRole.Source, 0) } } };
        var window = Show(host, 200, 100);

        var part = new Border { Background = Brushes.Lime, Width = 40, Height = 20 };
        var view = new Canvas { Children = { Ring(ConnectedRole.Destination, 60), part } };
        Canvas.SetTop(part, 60);
        Connected.SetAnchorAround(view, "ring");
        Connected.SetMotion(view, Presto.Build().Opacity(from: 0).Duration(200));
        host.Content = view;
        Render();
        var entering = Count(window, Colors.Lime) == 0;
        Advance(300);
        for (var i = 0; i < 60 && Count(window, Colors.Lime) != 800; i++)
        {
            Thread.Sleep(16);
            Render();
        }

        Check(entering && Count(window, Colors.Lime) == 800 && MovedOnScreen(window), $"the part {(entering ? "or the ring never came to rest" : "showed at rest before it entered")}");
    }

    private static Border Ring(ConnectedRole role, double x)
    {
        var ring = new Border { Background = Brushes.Red, Width = 40, Height = 20 };
        Canvas.SetLeft(ring, x);
        Connected.SetKey(ring, "ring");
        Connected.SetRole(ring, role);
        Connected.SetMotionOut(ring, Presto.Build().Duration(200));
        return ring;
    }

    private static void PagerTravel()
    {
        var pager = new Pager();
        foreach (var color in new[] { Colors.Red, Colors.Green, Colors.Blue })
            pager.Slides.Add(new Border { Background = new SolidColorBrush(color) });
        Show(new Panel { Children = { pager } });

        pager.GoTo(2);
        Advance(3000);

        var strip = Convert.ToDouble(PrestoAvalonia.Get(pager.GetVisualChildren().Single(), "X"));
        Check(Math.Abs(pager.Position.Value - 2) < 1e-3 && Math.Abs(strip + 400) < 1, $"the pager stopped at {pager.Position.Value}, strip {strip}");
    }

    private static void Draggable()
    {
        var target = new Border { Width = 50, Height = 50, Background = Brushes.Red };
        var container = new Canvas
        {
            Width = 200, Height = 200, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Children = { target },
        };
        var window = Show(container, 300, 300);
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { Container = container, Y = new DraggableAxisParams { Enabled = false } });

        Presto.Animate(draggable, new AnimationParams { ["X"] = 30, Duration = 100 });
        Advance(200);
        Check(draggable.X == 30, $"X animated by name stopped at {draggable.X}");

        // Thrown past the container's edge, so the release overshoots and springs back.
        window.MouseDown(new Point(55, 25), MouseButton.Left);
        for (var step = 1; step <= 10; step++)
        {
            window.MouseMove(new Point(55 + (step * 20), 25));
            s_frames.Advance(20);
        }
        window.MouseUp(new Point(255, 25), MouseButton.Left);
        Advance(3000);

        Check(draggable.X == 150, $"the throw settled at {draggable.X}");
    }

    private static void DraggableAutoScroll()
    {
        var target = new Border { Width = 50, Height = 50, Background = Brushes.Red };
        var scroller = new ScrollViewer
        {
            Width = 200, Height = 200, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Content = new Canvas { Width = 200, Height = 1000, Children = { target } },
        };
        var window = Show(scroller, 300, 300);
        PrestoAvalonia.CreateDraggable(target);

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(25, 195));
        Advance(200);
        window.MouseUp(new Point(25, 195), MouseButton.Left);

        Check(scroller.Offset.Y > 0, "the pointer sat in the bottom band but nothing scrolled");
    }

    private static void ContentSize()
    {
        var inner = new Border { Height = 20 };
        var host = new Border { Background = Brushes.Red, Child = new StackPanel { Children = { inner } }, VerticalAlignment = VerticalAlignment.Top };
        Show(host);
        host.AnimateContentSize(100, "linear");

        inner.Height = 60;
        Render();
        Advance(48);
        var halfway = host.Bounds.Height;
        Advance(100);

        Check(halfway is > 25 and < 55 && host.Bounds.Height == 60, $"the host was {halfway} halfway and ended at {host.Bounds.Height}");
    }

    private static void MorphSurface()
    {
        var surface = new MorphSurface
        {
            Content = Content(40, 0, 20, Brushes.Black),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var window = Show(surface);
        var shape = (Border)surface.GetVisualChildren().Single();

        surface.Content = Content(120, 40, 60, Brushes.Blue);
        Render();
        Advance(96);
        var color = ((ISolidColorBrush)shape.Background!).Color;
        var halfway = shape.Bounds.Height is > 41 and < 119 && shape.CornerRadius.TopLeft is > 5.1 and < 19.9 && color.B is > 0 and < 255;
        var piece = Count(window, Colors.Lime);
        Advance(1500);

        Check(halfway && piece is > 500 and < 3500, $"halfway the surface was {shape.Bounds.Height} high and {color}, and its piece {piece} pixels");
        Check(shape.Bounds.Height == 120 && shape.CornerRadius == new CornerRadius(20) && shape.Background == Brushes.Blue && Count(window, Colors.Lime) == 3600,
            $"it ended {shape.Bounds.Height} high with corners of {shape.CornerRadius} and a piece of {Count(window, Colors.Lime)} pixels");

        static Panel Content(double size, double left, double piece, IBrush background)
        {
            var keyed = new Border
            {
                Width = piece,
                Height = piece,
                Margin = new Thickness(left, 10, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Background = Brushes.Lime,
            };
            Controls.MorphSurface.SetKey(keyed, "piece");
            var content = new Panel { Width = size, Height = size, Children = { keyed } };
            Controls.MorphSurface.SetSurfaceCornerRadius(content, new CornerRadius(size == 40 ? 5 : 20));
            Controls.MorphSurface.SetSurfaceBackground(content, background);
            return content;
        }
    }

    private static void SelectionGlide()
    {
        var indicator = new Border { Background = Brushes.Red };
        var list = new ListBox { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        for (var i = 0; i < 5; i++)
            list.Items.Add(new Border { Width = 100, Height = 40 });
        Selection.SetIndicator(list, new FuncTemplate<Control?>(() => indicator));
        list.SelectedIndex = 0;
        Show(list, 200, 400);
        Advance(32);
        var from = indicator.Bounds.Y;

        list.SelectedIndex = 3;
        Advance(100);
        var halfway = indicator.Bounds.Y;
        Advance(1000);

        var to = list.ContainerFromIndex(3)!.TranslatePoint(default, list.Presenter!)!.Value.Y;
        Check(halfway > from && halfway < to && indicator.Bounds.Y == to, $"the indicator went {from}, {halfway}, {indicator.Bounds.Y} toward {to}");
    }

    private static void FollowChannels()
    {
        Follows(0d, 10d);
        Follows(0f, 10f);
        Follows(0, 10);
        Follows<IBrush>(Brushes.Red, Brushes.Blue, brush => ((ISolidColorBrush)brush).Color);
        Follows(Colors.Red, Colors.Blue);
        Follows(new Thickness(0), new Thickness(10));
        Follows(new CornerRadius(0), new CornerRadius(10));
        Follows(new Point(0, 0), new Point(10, 10));
        Follows(new Size(0, 0), new Size(10, 10));
        Follows(new Rect(0, 0, 0, 0), new Rect(10, 10, 10, 10));
        Follows(new Vector(0, 0), new Vector(10, 10));
        Follows(new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(1, 1, RelativeUnit.Relative));
        Follows(BoxShadows.Parse("0 0 0 0 Red"), BoxShadows.Parse("10 10 10 10 Blue"));
    }

    private static void Follows<T>(T from, T to, Func<T, object?>? key = null)
    {
        key ??= value => value;
        var channel = new Channel<T>();
        var source = new Pushed<T>(from);
        using var binding = Follow.Bind(channel, Channel<T>.ValueProperty, source, new FollowParams { Duration = 100, Ease = "linear" });

        source.Push(to);
        Advance(48);
        var halfway = key(channel.GetValue(Channel<T>.ValueProperty));
        Advance(100);
        var end = key(channel.GetValue(Channel<T>.ValueProperty));

        Check(!Equals(halfway, key(to)) && Equals(end, key(to)), $"{typeof(T).Name} went {halfway}, {end} toward {key(to)}");
    }

    private static void DistortRedraw()
    {
        var bar = new Border { Width = 40, Height = 20, Background = new SolidColorBrush(Colors.Red) };
        var distort = new Distort
        {
            Child = bar, Padding = new Thickness(20), Glitch = 6,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        var window = Show(distort, 100, 100);
        Render();

        bar.Background = new SolidColorBrush(Colors.Blue);
        Render();
        Render();

        Check(Count(window, Colors.Red) == 0 && Count(window, Colors.Blue) > 0, "the snapshot was not retaken after the child redrew");
    }

    private static readonly ShaderProgram s_tint = ShaderProgram.ColorFilter("""
        uniform float amount;
        layout(color) uniform half4 tint;
        half4 main(half4 c) { return half4(mix(c.rgb, tint.rgb * c.a, amount), c.a); }
        """);

    private static void ShaderUniforms()
    {
        var effect = new ShaderEffect(s_tint);
        Presto.Animate(effect, new AnimationParams { ["amount"] = 1, ["tint"] = TweenValue.Of(Colors.Blue), Duration = 100 });
        Advance(200);
        var red = new RenderTargetBitmap(new PixelSize(20, 20));
        using (var context = red.CreateDrawingContext())
            context.FillRectangle(Brushes.Red, new Rect(0, 0, 20, 20));
        var image = new FilteredImage { Source = red, Width = 20, Height = 20, ShaderEffect = effect };

        var pixel = Offscreen(image, 20, 10, 10);

        Check(effect["amount"] == 1 && pixel.R < 16 && pixel.B > 240, $"the tinted pixel drew red {pixel.R}, blue {pixel.B} at amount {effect["amount"]}");
    }

    private static void ShaderSource()
    {
        var lens = new ShaderEffect(ShaderProgram.Shader(
            "uniform shader content; uniform float2 size; half4 main(float2 p) { float2 c = size / 2; return content.eval(c + (p - c) * 0.5); }"));
        var image = new FilteredImage { Source = Square(Colors.Red, Colors.Blue), Width = 40, Height = 40, ShaderEffect = lens };

        var pixel = Offscreen(image, 40, 5, 5);

        Check(pixel.B > 240 && pixel.R < 16, $"the lens drew {pixel} in the red frame, not the magnified blue center");
    }

    private static void ShaderTransition()
    {
        var wipe = new ShaderEffect(ShaderProgram.Shader("uniform shader from; uniform shader to; uniform float2 size; uniform float progress;"
            + " half4 main(float2 p) { return p.x < size.x * progress ? to.eval(p) : from.eval(p); }"));
        var image = new FilteredImage { Source = Square(Colors.Red), Stretch = Stretch.Fill, Width = 40, Height = 40 };
        var animation = image.TransitionTo(Square(Colors.Blue),
            new ImageTransition { Kind = ImageTransitionKind.Shader, Effect = wipe, Builder = Presto.Build().Duration(100).Ease(Eases.None) });
        animation.Pause();
        animation.Seek(50);

        var (left, right) = (Offscreen(image, 40, 10, 20), Offscreen(image, 40, 30, 20));

        Check(left.B > 240 && left.R < 16 && right.R > 240 && right.B < 16, $"the half-way wipe drew {left} on the left and {right} on the right");
    }

    private static RenderTargetBitmap Square(Color color, Color? center = null)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(40, 40));
        using var context = bitmap.CreateDrawingContext();
        context.FillRectangle(new SolidColorBrush(color), new Rect(0, 0, 40, 40));
        if (center is { } inner)
            context.FillRectangle(new SolidColorBrush(inner), new Rect(10, 10, 20, 20));
        return bitmap;
    }

    private static Color Offscreen(Control control, int size, int x, int y)
    {
        control.Measure(new Size(size, size));
        control.Arrange(new Rect(0, 0, size, size));
        using var target = new RenderTargetBitmap(new PixelSize(size, size));
        target.Render(control);
        var pixel = new byte[4];
        var pinned = GCHandle.Alloc(pixel, GCHandleType.Pinned);
        target.CopyPixels(new PixelRect(x, y, 1, 1), pinned.AddrOfPinnedObject(), 4, 4);
        pinned.Free();
        return target.Format == PixelFormats.Rgba8888 ? Color.FromRgb(pixel[0], pixel[1], pixel[2]) : Color.FromRgb(pixel[2], pixel[1], pixel[0]);
    }

    private static void ShaderCanvasAnimate()
    {
        var canvas = new ShaderCanvas
        {
            ShaderEffect = new ShaderEffect(ShaderProgram.Shader("uniform float level; uniform float time; half4 main(float2 p) { return half4(level, 0, 1 - level, 1); }")),
            Width = 20,
            Height = 20,
        };
        var window = Show(canvas, 20, 20);
        var handle = canvas.Animate(b => b.Property("level", to: 1).Duration(100).Ease("linear"));

        // The render thread reads its own clock, so the animation takes real time.
        for (var i = 0; i < 60 && !handle.Then().IsCompleted; i++)
        {
            Thread.Sleep(16);
            Render();
        }
        Render();
        var pixel = At(window, 10, 10);

        Check(canvas.Scene!.Effect!["level"] == 1 && pixel.R > 240 && pixel.B < 16, $"the canvas drew red {pixel.R}, blue {pixel.B} at level {canvas.Scene.Effect["level"]}");
    }

    private static void RenderWarmUpArm()
    {
        RenderWarmUp.LayersDrawn = 0;
        RenderWarmUp.Arm(new PrestoOptions().WarmUpFilters().WarmUpShaders(s_tint));

        var window = Show(new Border());
        for (var frames = 0; frames < 4 && ElementComposition.GetElementChildVisual(window) is not null; frames++)
            Render();

        Check(RenderWarmUp.LayersDrawn == 9 && ElementComposition.GetElementChildVisual(window) is null, $"the warm-up drew {RenderWarmUp.LayersDrawn} layers");
    }

    private static void ShaderCacheAttach() =>
        AngleShaderCache.Attach(ElementComposition.GetElementVisual(Show(new Border()))!.Compositor);

    private static void SkiaBindings()
    {
        Check(AvaloniaSkia.DrawsWithSkiaSharp, "Avalonia.Skia does not count as drawing with SkiaSharp");
        Check(AvaloniaSkia.IsPlatform, "the platform does not count as drawing through Avalonia.Skia");
    }

    private static void SkiaLookup()
    {
        var rejected = false;
        try
        {
            ShaderProgram.Shader("half4 main(float2 p) { return nothing; }");
        }
        catch (FormatException)
        {
            rejected = true;
        }

        Check(rejected, "a bad program built, so no Skia backend compiled it");
        Check(ShaderSupport.CanDraw(s_tint), "a good program does not count as drawable");
    }

    private static void NeutralBlend()
    {
        var window = Show(new BlendedSquare(), 100, 100);

        Check(At(window, 10, 10) == Colors.Yellow, $"red added to green drew {At(window, 10, 10)}");
        Check(At(window, 30, 10) == Colors.Red, $"red after the pop drew {At(window, 30, 10)}");
    }

    /// <summary>A red bitmap drawn over green twice: added through the neutral backend, then plainly beside it.</summary>
    private sealed class BlendedSquare : Control, ICustomDrawOperation
    {
        private readonly RenderTargetBitmap _red = new(new PixelSize(20, 20));

        public BlendedSquare()
        {
            using var context = _red.CreateDrawingContext();
            context.FillRectangle(Brushes.Red, new Rect(0, 0, 20, 20));
        }

        Rect ICustomDrawOperation.Bounds => new(0, 0, 40, 20);

        public override void Render(DrawingContext context) => context.Custom(this);

        public void Render(ImmediateDrawingContext context)
        {
            context.FillRectangle(new ImmutableSolidColorBrush(Colors.Lime), new Rect(0, 0, 40, 20));
            var backend = new NeutralRenderBackend(context);
            backend.PushBlend(Blend.Add);
            context.DrawBitmap(_red, new Rect(0, 0, 20, 20));
            backend.Pop();
            context.DrawBitmap(_red, new Rect(20, 0, 20, 20));
        }

        public bool HitTest(Point p) => false;

        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);

        public void Dispose()
        {
        }
    }

    private static void CameraFlight()
    {
        foreach (var reduced in new[] { false, true })
        {
            Presto.Defaults.ReducedMotion = reduced;
            var board = new Border();
            Show(board);
            var camera = board.CreateTransformable();

            var flight = camera.FlyTo(new Rect(0, 0, 1, 1));
            Advance(3000);
            Presto.Defaults.ReducedMotion = false;

            Check(flight.Completed && camera.Zoom.Value == 4, $"the flight{(reduced ? " under reduced motion" : "")} stopped at a scale of {camera.Zoom.Value}");
        }
    }

    private static void SceneBatches()
    {
        var canvas = new CompositorCanvas { Scene = new BatchScene() };
        var window = Show(new Panel { Background = Brushes.Lime, Children = { canvas } }, 100, 100);
        Render();

        Check(At(window, 20, 20) == Colors.Yellow, $"a red dot added to green drew {At(window, 20, 20)}");
        Check(At(window, 50, 70) == Colors.Yellow, $"a red line added to green drew {At(window, 50, 70)}");
        Check(At(window, 80, 20) == Colors.Lime, $"beside the dot and the line is {At(window, 80, 20)}");
    }

    private sealed class BatchScene : CompositorScene
    {
        protected override void OnRender(ImmediateDrawingContext context, Size size)
        {
            FillDots(context, [new(new(20, 20), 8, Colors.Red)], Blend.Add);
            StrokeLines(context, [new(new(10, 70), 8), new(new(90, 70), 8)], [new(0, 2, Colors.Red)], Blend.Add);
        }
    }

    private static void GlyphShardsOf()
    {
        var outline = PrestoAvalonia.TextOutline("B", new Typeface(FontFamily.Default), 100);

        var shards = GlyphShards.Of(outline, 8, seed: 1);

        Check(shards.Count >= 4 && shards.All(shard => shard.Bounds.Width > 0), $"the outline broke into {shards.Count} shards");
    }

    private static void GlyphMorph()
    {
        var block = new TextBlock { Text = "8", FontSize = 60 };
        Show(block, 200, 200);

        var morph = Recipes.MorphGlyphs(block, "5");
        Advance(50);
        Check(!morph.Completed && AdornerLayer.GetAdornerLayer(block)!.Children.Count > 0, "the digit did not morph");
        Advance(3000);

        Check(morph.Completed && block.Text == "5", $"the block shows {block.Text}");
    }

    private static void ReorderMove()
    {
        ObservableCollection<int> items = [0, 1, 2, 3, 4];
        var list = new ItemsControl
        {
            ItemsSource = items,
            ItemTemplate = new FuncDataTemplate<int>((_, _) => new Border { Width = 40, Height = 20, Background = Brushes.Blue, HorizontalAlignment = HorizontalAlignment.Left }),
            VerticalAlignment = VerticalAlignment.Top,
        };
        Reorder.SetEnabled(list, true);
        var window = Show(list, 100, 200);

        window.MouseDown(new Point(10, 30), MouseButton.Left);
        window.MouseMove(new Point(10, 65));
        window.MouseUp(new Point(10, 65), MouseButton.Left);
        Advance(1000);

        Check(items.SequenceEqual([0, 2, 1, 3, 4]), $"the items are {string.Join(", ", items)}");
    }

    private static void ReorderFiltered()
    {
        ObservableCollection<int> source = [0, -1, 1, 2, 3, 4];
        using var view = new FilteredView<int>(source, n => n >= 0);
        var list = new ItemsControl
        {
            ItemsSource = view,
            ItemTemplate = new FuncDataTemplate<int>((_, _) => new Border { Width = 40, Height = 20, Background = Brushes.Blue, HorizontalAlignment = HorizontalAlignment.Left }),
            VerticalAlignment = VerticalAlignment.Top,
        };
        Reorder.SetEnabled(list, true);
        var window = Show(list, 100, 200);

        window.MouseDown(new Point(10, 30), MouseButton.Left);
        window.MouseMove(new Point(10, 65));
        window.MouseUp(new Point(10, 65), MouseButton.Left);
        Advance(1000);

        Check(source.SequenceEqual([0, -1, 2, 1, 3, 4]), $"the source is {string.Join(", ", source)}");
    }

    private static void HiddenPeers()
    {
        var pane = new Border { Child = new TextBlock { Text = "pane" } };
        var modal = new Modal { Content = new TextBlock { Text = "modal" } };
        var host = new ContentControl { Content = new Panel { Children = { pane, modal } } };
        Show(host);
        var root = ControlAutomationPeer.CreatePeerForElement(host);
        var before = Texts(root);

        modal.IsOpen = true;
        HiddenPeer.Set(pane, true);
        var hidden = Texts(root);
        modal.IsOpen = false;
        HiddenPeer.Set(pane, false);

        Check((before, hidden, Texts(root)) == ("pane", "modal", "pane"), $"automation read '{before}', then '{hidden}', then '{Texts(root)}'");

        static string Texts(AutomationPeer peer) => string.Join(' ', peer.GetChildren()
            .Select(child => child.GetAutomationControlType() == AutomationControlType.Text ? child.GetName() : Texts(child))
            .Where(text => text.Length > 0));
    }

    private static void DotLottie()
    {
        var composition = LottieComposition.LoadAsync(new Uri("avares://MonacoLabs.Presto.AotProbe/badge.lottie")).GetAwaiter().GetResult();
        var view = new LottieView
        {
            Composition = composition, Width = 100, Height = 100,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        var window = Show(view, 100, 100);
        Render();

        // The archive's 40x40 red image is inlined and drawn.
        var red = Count(window, Colors.Red);
        Check(composition.AnimationIds.SequenceEqual(["badge"]) && red > 1000, $"ids {string.Join(", ", composition.AnimationIds)}, {red} red pixels");
    }

    private static void DevToolsRow()
    {
        var box = new Border { Name = "Hero", Width = 50, Height = 50 };
        var window = Show(new Panel { Children = { box } }, 900, 500);
        PrestoDevTools.Open(window);

        box.Animate(new() { ["Opacity"] = 0, Duration = 1000 });
        Advance(100);

        var texts = window.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).ToList();
        var progress = window.GetVisualDescendants().OfType<ProgressBar>().Any(bar => bar.Value > 0);
        PrestoDevTools.Close(window);
        Check(texts.Contains("Hero") && texts.Contains("Visual.Opacity") && progress, "the row does not show the animation's target, property and progress");
    }

    private static void RegisteredTarget()
    {
        Presto.RegisterTarget<Gauge>();
        var gauge = new Gauge();

        Presto.Animate(gauge, new() { ["Level"] = 10, Duration = 100 });
        Advance(200);

        Check(gauge.Level == 10, $"the level stopped at {gauge.Level}");
    }

    private sealed class Gauge
    {
        public double Level { get; set; }
    }

    private sealed class Channel<T> : AvaloniaObject
    {
#pragma warning disable AVP1002 // never referenced from XAML
        public static readonly StyledProperty<T> ValueProperty = AvaloniaProperty.Register<Channel<T>, T>("Value");
#pragma warning restore AVP1002
    }

    private sealed class Pushed<T>(T value) : IObservable<T>, IDisposable
    {
        private IObserver<T>? _observer;

        public void Push(T next) => _observer?.OnNext(next);

        public IDisposable Subscribe(IObserver<T> observer)
        {
            _observer = observer;
            observer.OnNext(value);
            return this;
        }

        public void Dispose() => _observer = null;
    }

    private static void ShineSweep()
    {
        var shine = new Shine { Width = 100, Height = 50 };
        Show(shine);

        shine.Animate(new() { ["Position"] = TweenValue.FromTo(0, 1), Duration = 100 });
        Advance(200);

        Check(shine.Position == 1, $"the shine stopped at {shine.Position}");
    }

    private static void DigitRollLands()
    {
        var roll = new DigitRoll(9, "0");

        var animation = Recipes.RollDigits(roll, 10, duration: 100);
        Advance(50);
        var rolling = roll.Columns[0].Progress;
        Advance(300);

        Check(rolling is > 0 and < 1 && animation.Completed && roll.Columns.Count == 2 && roll.Columns[1].IsAtRest, $"the units column was at {rolling} halfway");
    }

    private static void IconMorph()
    {
        var path = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M4,4 L20,12 L4,20 Z"), Fill = Brushes.Red };
        Show(path);
        var check = Geometry.Parse("M4,4 L20,4 L20,20 Z");

        var animation = Recipes.MorphIcon(path, check, fit: false, duration: 100);
        Advance(50);
        var between = path.Data;
        Advance(200);

        Check(between != check && animation.Completed && path.Data == check, "the icon never landed on the second one");
    }

    private static void ParallaxLayers()
    {
        var far = new Border { Width = 100, Height = 100 };
        Parallax.SetDepth(far, -.5);
        Parallax.SetCover(far, true);
        var near = new Border { Width = 100, Height = 100 };
        Parallax.SetDepth(near, 1);
        var host = new Panel { Children = { far, near } };
        var shift = Presto.CreateMotionValue(0);
        Parallax.SetScene(host, new ParallaxScene { Shift = 20 });
        Parallax.SetShiftX(host, shift);
        Show(host);

        shift.Set(1);
        Advance(32);

        var (back, front) = (far.RenderTransform!.Value, near.RenderTransform!.Value);
        Check(back.M31 == -10 && back.M11 == 1.2 && front.M31 == 20 && front.M11 == 1, $"the layers stopped at {back} and {front}");
    }

    private static void AnimatedTextMembers()
    {
        foreach (var thread in (AnimationThread[])[AnimationThread.UIThread, AnimationThread.Compositor])
        {
            var text = new AnimatedText { Text = "I", FontSize = 80, FontWeight = FontWeight.Bold, Foreground = Brushes.Blue };
            Canvas.SetTop(text, -50); // brings the stem to the row MovedOnScreen reads
            var window = Show(new Canvas { Children = { text } });
            var stem = (int)text.Glyphs[0].Slot.Center.X;

            PrestoAvalonia.Animate(text.Glyphs, new AnimationParams { ["X"] = 100, ["Foreground"] = "#ff0000", Duration = 200, Ease = "linear" }, thread);
            Advance(300);

            Check(MovedOnScreen(window, stem, stem + 100), $"the glyph never turned red 100 to the right on {thread}");
        }
    }

    private static void ReducedMotionBinding()
    {
        var view = new ReducedMotionProbeView();
        var before = (view.Still.IsVisible, view.Moving.IsVisible);

        Presto.Defaults.ReducedMotion = true;
        var reduced = (view.Still.IsVisible, view.Moving.IsVisible);
        Presto.Defaults.ReducedMotion = false;

        Check(before == (false, true) && reduced == (true, false), $"the views went from {before} to {reduced}");
    }

    private static void SkeletonSpan()
    {
        var border = new Border { Background = Brushes.Red, Width = 40, Height = 20 };
        var shape = new Avalonia.Controls.Shapes.Rectangle { Fill = Brushes.Red, Width = 40, Height = 20 };
        Canvas.SetLeft(shape, 60);
        var span = new Canvas { Width = 100, Height = 20, Children = { border, shape } };
        foreach (var bone in span.Children)
            Skeleton.SetIsBone(bone, true);
        Skeleton.SetHighlight(span, Colors.Blue);
        Skeleton.SetIsActive(span, true);
        var window = Show(new Canvas { Children = { span } }, 100, 100);

        // The engine stands still here, so only the render thread can move the band.
        var (first, second) = (false, false);
        for (var i = 0; i < 180 && !(first && second); i++)
        {
            Thread.Sleep(16);
            Render();
            first |= At(window, 20, 10) != Colors.Red;
            second |= At(window, 80, 10) != Colors.Red;
        }
        Skeleton.SetIsActive(span, false);
        Render();
        Render();

        Check(first && second && Count(window, Colors.Red) == 2 * 40 * 20, $"the band crossed the border: {first}, the shape: {second}, and left {Count(window, Colors.Red)} red pixels");
    }

    private static void FoldFromOrigin()
    {
        var view = new FoldProbeView();
        var rows = new ObservableCollection<FoldProbeRow>();
        view.Rows.ItemsSource = rows;
        var window = Show(view);
        Render();

        for (var i = 0; i < 3; i++)
            rows.Add(new(IsOrigin: i == 2));
        Render();
        Advance(100);
        var unfolding = Row(0).Bounds.Height * (double)PrestoAvalonia.Get(Row(0), "ScaleY")!;
        Advance(600);
        Check(unfolding is > 0 and < 20 && Count(window, Colors.Red) == 200 * 60, $"the first row unfolded through {unfolding} to {Count(window, Colors.Red)} red pixels");

        rows.Clear();
        Render();
        var delays = OverlayLayer.GetOverlayLayer(window)!.GetVisualDescendants().OfType<Image>()
            .Select(ghost => Presto.GetAnimations(ghost).Single().Delay).ToArray();
        Advance(700);
        Check(delays is [60, 30, 0] && Count(window, Colors.Red) == 0, $"the ghosts folded after {string.Join(", ", delays)} and left {Count(window, Colors.Red)} red pixels");

        Border Row(int index) => (Border)((ContentPresenter)view.Rows.ContainerFromIndex(index)!).Child!;
    }
}
