using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto;

/// <summary>
/// One open of a popup that uses <see cref="Popover"/>: plays Open on the presenter, then turns the first cancellable
/// close into Close and the exits of the content, closing the popup for real through <see cref="Popup.Close"/> once they
/// end. A <see cref="Popup"/> owner is held open instead, its base <c>IsOpen</c> read by <see cref="StartPolling"/>. A
/// <see cref="ToolTip"/>, and a held popup closed past <c>IsOpen</c>, close at once while Close plays on a ghost.
/// </summary>
internal sealed class PopoverRun : IHideExit
{
    private readonly AvaloniaObject _owner;
    private readonly Control _presenter;
    private readonly Popup _popup;
    private readonly IDisposable? _transitions;
    private readonly AnimatedValue<bool>? _hold;
    private readonly Action? _stopPolling;
    private Point? _drawnAt;
    private Animation? _open;
    private Animation? _close;
    private AnimationBuilder? _closeBuilder;
    private Action? _closeEnded;
    // Close and the content's exits, from the canceled close to the popup's close or until they have played back.
    private HideBatch? _batch;
    private bool _releasing;
    private bool _overwritten;

    /// <summary>
    /// Starts reading a held popup's base <c>IsOpen</c>, which no notification reports, and returns how to stop. A
    /// dispatcher timer rather than an engine timer, so an open popup lets the engine idle.
    /// </summary>
    internal static Func<Action, Action> StartPolling = poll =>
        new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Background, Dispatcher.UIThread, (_, _) => poll()).Stop;

    public PopoverRun(AvaloniaObject owner, Control presenter, Popup popup)
    {
        _owner = owner;
        _presenter = presenter;
        _popup = popup;
        if (owner is PopupFlyoutBase flyout)
            flyout.Closing += HandleClosing;
        if (owner is ContextMenu menu)
        {
            menu.Closing += HandleClosing;
            menu.Opening += HandleOpening;
        }
        if (owner == popup &&
            (Popover.Builder(Popover.CloseProperty, owner, presenter) is not null || Presence.SurfaceHost(presenter, Presence.ExitOnHideProperty) is not null))
        {
            // Pushed at open, since a hold taken in IsOpen's change notification comes after the popup has closed.
            _hold = new AnimatedValue<bool>(popup, Popup.IsOpenProperty);
            _hold.Push(true);
            _stopPolling = StartPolling(Poll);
        }
        if (presenter is ToolTip || _hold is not null)
            presenter.LayoutUpdated += RecordPosition;
        _transitions = ThemeTransitions.Lift(presenter, presenter.Transitions, Visual.OpacityProperty);
    }

    private bool Closing => _batch is { Back: false };

    public void Open()
    {
        if (Presence.SurfaceHost(_presenter, Presence.EnterOnShowProperty) is not null)
            Presence.EnterOnOpen(_presenter);
        if (Popover.Builder(Popover.OpenProperty, _owner, _presenter) is { } open)
            _open = Play(open.Resolve());
    }

    public void End()
    {
        Presence.CancelRevealed(_presenter);
        if (_owner is PopupFlyoutBase flyout)
            flyout.Closing -= HandleClosing;
        if (_owner is ContextMenu menu)
        {
            menu.Closing -= HandleClosing;
            menu.Opening -= HandleOpening;
        }
        _presenter.LayoutUpdated -= RecordPosition;
        // Light dismiss and a detach close past IsOpen, overriding the hold's value and leaving the base true underneath.
        var bypassed = _hold is not null && !_popup.IsOpen && _popup.GetBaseValue(Popup.IsOpenProperty).GetValueOrDefault();
        if (_presenter is ToolTip || bypassed)
            Ghost();
        _batch?.Release();
        _open?.Revert();
        _transitions?.Dispose();
        _stopPolling?.Invoke();
        _hold?.Dispose();
        if (bypassed)
            _popup.ClearValue(Popup.IsOpenProperty);
        // Posted, since a template binding has yet to write the close back and would reopen the popup.
        if (_overwritten)
        {
            Dispatcher.UIThread.Post(() =>
        {
            if (!_popup.IsOpen)
                _popup.ClearValue(Popup.IsOpenProperty);
        });
        }
    }

    /// <summary>Closes a <see cref="Popup"/> owner, taking back the value written under its hold once closed, as that would shadow a template binding.</summary>
    public void Close()
    {
        if (_hold is null)
        {
            _popup.Close();
            return;
        }
        _overwritten = true;
        _popup.IsOpen = false;
        Poll();
    }

    private void HandleClosing(object? sender, CancelEventArgs e)
    {
        // A detaching target still reads as attached inside its detach handlers, so the cut is found through its parents.
        // A presenter already detached, as a native popup is when its window closes first, has nothing left to animate.
        if (_releasing || e.Cancel || _popup.PlacementTarget?.FindAncestorOfType<TopLevel>(includeSelf: true) is null ||
            !_presenter.IsAttachedToVisualTree())
        {
            return;
        }

        e.Cancel = Closing || PlayClose();
    }

    private void Poll()
    {
        var open = _popup.GetBaseValue(Popup.IsOpenProperty).GetValueOrDefault();
        if (open && Closing)
            _batch!.PlayBack();
        else if (!open && !Closing && !PlayClose())
            CloseNow();
    }

    private bool PlayClose()
    {
        if (Presto.Defaults.ReducedMotion)
            return false;
        if (_batch is not null)
        {
            _batch.PlayForward();
            return true;
        }
        var content = Presence.SurfaceHost(_presenter, Presence.ExitOnHideProperty);
        _closeBuilder = Popover.Builder(Popover.CloseProperty, _owner, _presenter);
        if (content is null && _closeBuilder is null)
            return false;
        HideBatch batch = null!;
        batch = new HideBatch(content is null ? null : _presenter, Presence.GetHideOrder(content ?? _presenter), AnimationThread.UIThread, _closeBuilder is null ? null : this, () => EndClose(batch));
        batch.Start();
        // An instant close, as PrestoDefaults.ReduceAll makes every one, has nothing to wait for.
        if (batch.IsReleased)
            return false;
        _batch = batch;
        return true;
    }

    private void EndClose(HideBatch batch)
    {
        if (_batch == batch && !batch.Back)
            CloseNow();
        if (batch.IsReleased)
            return;
        _batch = null;
        batch.Release();
    }

    void IHideExit.Start(Action ended)
    {
        _close = Play(_closeBuilder!.Resolve());
        _closeEnded = ended;
        _close.WhenEnded(ended);
    }

    void IHideExit.PlayBack()
    {
        if (!_close!.Began)
        {
            _closeEnded!();
            return;
        }
        _close.Reverse();
        _close.WhenEnded(_closeEnded!);
    }

    void IHideExit.PlayForward()
    {
        _close!.Play();
        _close.WhenEnded(_closeEnded!);
    }

    void IHideExit.Revert(bool hidden)
    {
        _close?.Revert();
        _close = null;
    }

    private void HandleOpening(object? sender, CancelEventArgs e)
    {
        if (!Closing)
            return;
        _batch!.PlayBack();
        // Escape and ContextMenu.Close leave IsOpen false under the canceled close, where a later close would write nothing.
        _popup.SetCurrentValue(Popup.IsOpenProperty, true);
    }

    private void CloseNow()
    {
        if (_hold is not null)
        {
            _hold.Dispose();
            return;
        }
        _releasing = true;
        _popup.Close();
        _releasing = false;
    }

    private void RecordPosition(object? sender, EventArgs e)
    {
        // Through the screen, since a native popup is not in the anchor's window, and untransformed, as the ghost is placed.
        if (TopLevel.GetTopLevel(_popup.PlacementTarget ?? _popup) is { } top && _presenter.GetVisualParent() is { } parent)
            _drawnAt = top.PointToClient(parent.PointToScreen(_presenter.Bounds.Position));
    }

    private void Ghost()
    {
        // A popup leaving the logical tree, as it does with its anchor, closes at once.
        if (!((ILogical)_popup).IsAttachedToLogicalTree || Popover.Builder(Popover.CloseProperty, _owner, _presenter) is not { } close ||
            Presto.Defaults.ReducedMotion || _drawnAt is not { } position || TopLevel.GetTopLevel(_popup.PlacementTarget ?? _popup) is not { } top)
        {
            return;
        }
        // Losing :open has dropped the Fluent tooltip's opacity to 0.
        using var opaque = _presenter is ToolTip ? _presenter.SetValue(Visual.OpacityProperty, 1d, BindingPriority.Animation) : null;
        Presence.Ghost(_presenter, top, position, close, AnimationThread.UIThread, _popup.FlowDirection == FlowDirection.RightToLeft);
    }

    private Animation Play(AnimationParams parameters)
    {
        PrestoAvalonia.EnsureInitialized();
        using var origin = PrestoDiagnostics.Origin("Popover");
        return Presto.Animate(_presenter, parameters with { HostLifetime = WhenDetached.Continue });
    }
}
