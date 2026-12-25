using Avalonia;
using Avalonia.Controls;

namespace MonacoLabs.Presto;

/// <summary>The wait behind <see cref="PrestoAvalonia.AfterArrange"/>: runs its action after the first layout pass that leaves the control with a size.</summary>
internal sealed class ArrangeWait : IRevertible, IReleasable
{
    private readonly Control _control;
    private readonly Scope? _scope = Engine.Current.CurrentScope;
    private Action? _action;

    internal ArrangeWait(Control control, Action action)
    {
        _control = control;
        _action = action;
        _scope?.Register(this);
        control.LayoutUpdated += HandleLayoutUpdated;
        control.DetachedFromVisualTree += HandleDetached;
        control.InvalidateArrange();
    }

    public void Revert() => Stop();

    bool IReleasable.IsReleased => _action == null;

    private Action? Stop()
    {
        var action = _action;
        if (action == null)
            return null;
        _action = null;
        _control.LayoutUpdated -= HandleLayoutUpdated;
        _control.DetachedFromVisualTree -= HandleDetached;
        return action;
    }

    private void HandleLayoutUpdated(object? sender, EventArgs e)
    {
        if (_control.Bounds is { Width: 0 } or { Height: 0 } || Stop() is not { } action)
            return;
        if (_scope is { } scope)
            scope.Execute(_ => action());
        else
            action();
    }

    private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs e) => Stop();
}
