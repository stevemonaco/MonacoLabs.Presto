using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Data;
using Avalonia.Threading;

namespace MonacoLabs.Presto;

/// <summary>
/// The exits in flight under a host in <see cref="PresenceMode.Wait"/>, and what arrived or was shown under it meanwhile, held at
/// opacity 0 until the last exit ends. A content host's new content is held whether or not it has a lifecycle builder.
/// </summary>
internal sealed class PresenceWaiting(Control host)
{
    private static readonly AttachedProperty<PresenceWaiting?> WaitingProperty =
        AvaloniaProperty.RegisterAttached<Control, PresenceWaiting?>("Waiting", typeof(Presence));

    private readonly List<(Control Element, IDisposable Opacity, Action? Play)> _held = [];
    private AvaloniaObject? _content;
    private int _exits;

    public static PresenceWaiting? Of(Control host) => host.GetValue(WaitingProperty);

    public static PresenceWaiting Start(Control host, Visual from)
    {
        var waiting = host.GetValue(WaitingProperty);
        if (waiting is null)
        {
            waiting = new PresenceWaiting(host);
            host.SetValue(WaitingProperty, waiting);
        }
        waiting._exits++;
        if (waiting._content is null && from is ContentPresenter or Decorator)
        {
            waiting._content = from;
            from.PropertyChanged += waiting.HandleContent;
        }
        return waiting;
    }

    public void Ended()
    {
        if (--_exits == 0)
            Release();
    }

    public void Hold(Control element, Action? play)
    {
        var opacity = element.SetValue(Visual.OpacityProperty, 0d, BindingPriority.Animation)!;
        // An element shown again while held replaces its entrance; a content root's builderless hold keeps it.
        var i = _held.FindIndex(held => held.Element == element);
        if (i >= 0)
        {
            _held[i].Opacity.Dispose();
            _held[i] = (element, opacity, play ?? _held[i].Play);
            return;
        }
        _held.Add((element, opacity, play));
        element.DetachedFromVisualTree += Drop;
    }

    public void Release()
    {
        if (host.GetValue(WaitingProperty) == this)
            host.ClearValue(WaitingProperty);
        if (_content is not null)
            _content.PropertyChanged -= HandleContent;
        _content = null;
        var held = _held.ToArray();
        _held.Clear();
        foreach (var (element, opacity, _) in held)
        {
            element.DetachedFromVisualTree -= Drop;
            opacity.Dispose();
        }
        // Every hold is lifted first, so no entrance starts from a held opacity.
        foreach (var (_, _, play) in held)
            play?.Invoke();
        ArrivalBatch.ResolveLaidOut();
    }

    private void HandleContent(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if ((e.Property == ContentPresenter.ChildProperty || e.Property == Decorator.ChildProperty) && e.NewValue is Control content)
            Hold(content, null);
    }

    private void Drop(object? sender, VisualTreeAttachmentEventArgs e)
    {
        for (var i = _held.Count - 1; i >= 0; i--)
        {
            if (_held[i].Element != sender)
                continue;
            _held[i].Element.DetachedFromVisualTree -= Drop;
            // Descendants detach after their root and must still see it hidden, so they are not ghosted.
            Dispatcher.UIThread.Post(_held[i].Opacity.Dispose);
            _held.RemoveAt(i);
        }
    }
}
