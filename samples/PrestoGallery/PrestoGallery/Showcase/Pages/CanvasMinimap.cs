using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace PrestoGallery.Showcase.Pages;

/// <summary>The Canvas page's board in small, with a rectangle around what the view shows.</summary>
public sealed class CanvasMinimap : Control
{
    private static readonly ImmutableSolidColorBrush s_glass = new(Palette.Ink.Color, .15);
    private static readonly ImmutablePen s_edge = new(Palette.Border);
    private static readonly ImmutablePen s_frame = new(Palette.Ink, 1.5);

    private readonly double _scale;
    private IPointer? _pointer;
    // From the pointer to the middle of the rectangle, in board units.
    private Vector _hold;

    public CanvasMinimap()
    {
        Width = 120;
        _scale = Width / CanvasLayout.Board.Width;
        Height = CanvasLayout.Board.Height * _scale;
        ClipToBounds = true;
    }

    /// <summary>Asks for the view to be centered on a point of the board.</summary>
    public event Action<Point>? Dragged;

    /// <summary>What the view shows, in board coordinates.</summary>
    public Rect View
    {
        get;
        set
        {
            field = value;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Palette.Surface, s_edge, new Rect(Bounds.Size).Deflate(.5), 6, 6);
        // Dim enough for the rectangle to show over the lightest of them.
        using (context.PushOpacity(.5))
        {
            foreach (var cluster in CanvasLayout.Clusters)
                context.DrawRectangle(cluster.Fill, null, cluster.Bounds * _scale, 2, 2);
        }
        context.DrawRectangle(s_glass, s_frame, View * _scale, 2, 2);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_pointer != null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        _pointer = e.Pointer;
        _pointer.Capture(this);
        var at = e.GetPosition(this) / _scale;
        _hold = View.Contains(at) ? View.Center - at : default;
        Drag(e);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer == _pointer)
            Drag(e);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (e.Pointer == _pointer)
            _pointer = null;
    }

    private void Drag(PointerEventArgs e)
    {
        Dragged?.Invoke((e.GetPosition(this) / _scale) + _hold);
        e.Handled = true;
        // The page's scroller would take a touch drag.
        e.PreventGestureRecognition();
    }
}
