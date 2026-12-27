using System.Collections;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto.Gestures;

namespace MonacoLabs.Presto.Tests;

public class PressWatcherTests : BridgeTestBase
{
    private static readonly Point s_inside = new(50, 100);
    private static readonly Point s_outside = new(150, 100);

    public enum Ending { Release, ReleaseOutside, HandledRelease, CaptureByNothing, CaptureByAnother }

    [AvaloniaTheory]
    [InlineData(Ending.Release, true)]
    [InlineData(Ending.ReleaseOutside, true)]
    [InlineData(Ending.HandledRelease, true)]
    [InlineData(Ending.CaptureByNothing, false)]
    [InlineData(Ending.CaptureByAnother, false)]
    public void EndsOnceOnAReleaseOrALostCapture(Ending ending, bool released)
    {
        var (window, owner, other) = Stage();
        if (ending == Ending.HandledRelease)
            window.AddHandler(InputElement.PointerReleasedEvent, (_, e) => e.Handled = true, RoutingStrategies.Tunnel);
        var handlers = Handlers(window, owner);
        var touch = new Touch(window);
        // A release outside the owner goes there only when nothing captured the pointer.
        var pointer = ending == Ending.ReleaseOutside ? touch.Down(1, s_inside).Pointer : touch.Press(1, s_inside);
        List<bool> endings = [];
        _ = new PressWatcher(owner, pointer, endings.Add);

        touch.Press(2, s_inside);
        touch.Up(2, s_inside);
        Assert.Empty(endings);

        if (ending == Ending.CaptureByNothing)
            pointer.Capture(null);
        else if (ending == Ending.CaptureByAnother)
            pointer.Capture(other);
        else
            touch.Up(1, ending == Ending.ReleaseOutside ? s_outside : s_inside);
        Assert.Equal([released], endings);
        Assert.Equal(handlers, Handlers(window, owner));

        if (!released)
            touch.Up(1, s_inside);
        Assert.Equal([released], endings);
    }

    [AvaloniaFact]
    public void AStoppedWatchReportsNothing()
    {
        var (window, owner, _) = Stage();
        var handlers = Handlers(window, owner);
        var touch = new Touch(window);
        List<bool> endings = [];
        var watch = new PressWatcher(owner, touch.Press(1, s_inside), endings.Add);

        watch.Stop();
        Assert.Equal(handlers, Handlers(window, owner));
        touch.Up(1, s_inside);

        Assert.Empty(endings);
    }

    private static (Window Window, Border Owner, Border Other) Stage()
    {
        var owner = new Border { Width = 100, Background = Brushes.Red };
        var other = new Border { Width = 100, Background = Brushes.Blue };
        return (Show(new StackPanel { Orientation = Orientation.Horizontal, Children = { owner, other } }), owner, other);
    }

    private static (int Released, int CaptureLost) Handlers(Window window, Border owner) =>
        (Handlers(window, InputElement.PointerReleasedEvent), Handlers(owner, InputElement.PointerCaptureLostEvent));

    private static int Handlers(Interactive element, RoutedEvent routedEvent)
    {
        var handlers = typeof(Interactive).GetField("_eventHandlers", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return ((handlers.GetValue(element) as IDictionary)?[routedEvent] as ICollection)?.Count ?? 0;
    }
}
