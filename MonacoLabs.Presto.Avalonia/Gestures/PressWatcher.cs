using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace MonacoLabs.Presto.Gestures;

/// <summary>
/// Reports once how one pointer's press on a control ended: true for a release, anywhere in the window, and false for a
/// capture lost to nothing or to an element outside the control.
/// </summary>
internal sealed class PressWatcher
{
    private readonly Control _owner;
    private readonly TopLevel? _root;
    private readonly IPointer _pointer;
    private readonly Action<bool> _ended;

    public PressWatcher(Control owner, IPointer pointer, Action<bool> ended)
    {
        _owner = owner;
        _root = TopLevel.GetTopLevel(owner);
        _pointer = pointer;
        _ended = ended;
        // At the root, so a release outside the owner counts when nothing holds the capture.
        _root?.AddHandler(InputElement.PointerReleasedEvent, HandleReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
        owner.AddHandler(InputElement.PointerCaptureLostEvent, HandleCaptureLost, RoutingStrategies.Direct, handledEventsToo: true);
    }

    /// <summary>Ends the watch without a report.</summary>
    public void Stop()
    {
        _root?.RemoveHandler(InputElement.PointerReleasedEvent, HandleReleased);
        _owner.RemoveHandler(InputElement.PointerCaptureLostEvent, HandleCaptureLost);
    }

    private void HandleReleased(object? sender, PointerReleasedEventArgs e) => End(e.Pointer, released: true);

    private void HandleCaptureLost(object? sender, PointerCaptureLostEventArgs e) => End(e.Pointer, released: false);

    private void End(IPointer pointer, bool released)
    {
        if (pointer != _pointer)
            return;
        Stop();
        _ended(released);
    }
}
