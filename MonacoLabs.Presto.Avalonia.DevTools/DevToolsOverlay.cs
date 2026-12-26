using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace MonacoLabs.Presto.DevTools;

/// <summary>Docks the panel to the bottom of the inspected window's <see cref="OverlayLayer"/>, resizable from its top edge.</summary>
internal sealed class DevToolsOverlay : Panel, IDevToolsHost
{
    private const double MinDockHeight = 80;

    private readonly Panel _dock;
    private readonly Border _grip;
    private Action? _detached;
    private double _dockHeight = 260;
    private Control? _layer;

    /// <param name="panel">The panel to show.</param>
    /// <param name="detached">Told the overlay left the visual tree other than by <see cref="Release"/>, which must not remove it again from inside that detach.</param>
    internal DevToolsOverlay(DevToolsPanel panel, Action detached)
    {
        _detached = detached;
        View = panel;
        ZIndex = int.MaxValue;
        _grip = new Border { Height = 5, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.SizeNorthSouth) };
        _dock = new Panel { VerticalAlignment = VerticalAlignment.Bottom, Height = _dockHeight, Children = { panel, _grip } };
        _grip.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(_grip).Properties.IsLeftButtonPressed)
                return;
            e.Pointer.Capture(_grip);
            e.Handled = true;
        };
        _grip.PointerMoved += (_, e) =>
        {
            if (!e.GetCurrentPoint(_grip).Properties.IsLeftButtonPressed)
                return;
            _dockHeight = Math.Clamp(Bounds.Height - e.GetPosition(this).Y, MinDockHeight, Math.Max(MinDockHeight, Bounds.Height));
            _dock.Height = _dockHeight;
        };
        _grip.PointerReleased += (_, e) =>
        {
            if (ReferenceEquals(e.Pointer.Captured, _grip))
                e.Pointer.Capture(null);
        };
        Children.Add(_dock);
        panel.Host = this;
        Collapse(panel.Collapse.IsChecked == true);
    }

    public DevToolsMode Mode => DevToolsMode.Floating;

    internal DevToolsPanel View { get; }

    internal Panel Dock => _dock;

    internal Border Grip => _grip;

    public void Release()
    {
        _detached = null;
        _dock.Children.Remove(View);
        (Parent as Panel)?.Children.Remove(this);
    }

    public void Collapse(bool collapsed)
    {
        _grip.IsVisible = !collapsed;
        _dock.Height = collapsed ? double.NaN : _dockHeight;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _layer = Parent as Control;
        if (_layer is null)
            return;
        _layer.SizeChanged += LayerSizeChanged;
        Fit();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_layer != null)
            _layer.SizeChanged -= LayerSizeChanged;
        _layer = null;
        _detached?.Invoke();
    }

    private void LayerSizeChanged(object? sender, SizeChangedEventArgs e) => Fit();

    private void Fit()
    {
        Width = _layer!.Bounds.Width;
        Height = _layer.Bounds.Height;
    }
}
