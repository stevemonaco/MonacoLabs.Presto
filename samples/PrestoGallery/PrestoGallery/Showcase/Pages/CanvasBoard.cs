using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// The Canvas page's content: a layer per level of detail, each with a visual per card or cluster. A layer that does not show,
/// and a card or cluster out of view, is not visible, so it costs no layout or drawing.
/// </summary>
public sealed class CanvasBoard : Panel
{
    /// <summary>The scale from which cards show instead of their cluster's block.</summary>
    public const double CardsFrom = .22;

    /// <summary>The scale from which cards show their full content instead of a title.</summary>
    public const double DetailsFrom = .75;

    private static readonly FollowParams s_fade = new() { Duration = 200, Ease = Eases.OutQuad };

    private readonly Canvas _frames;
    private readonly Canvas _titles;
    private readonly Canvas _details;
    private readonly Canvas _blocks;
    private readonly Canvas[] _layers;
    private readonly Rectangle _ring = new() { Stroke = Palette.Ink, RadiusX = 14, RadiusY = 14, IsVisible = false };
    private Rect _view;
    private CanvasCard? _current;

    public CanvasBoard()
    {
        (Width, Height) = CanvasLayout.Board;
        _frames = Layer(CanvasLayout.Clusters.Select(cluster => (Frame(cluster), cluster.Bounds)));
        _titles = Layer(CanvasLayout.Cards.Select(card => ((Control)new CanvasCardView(card, isFull: false), card.Bounds)));
        _details = Layer(CanvasLayout.Cards.Select(card => ((Control)new CanvasCardView(card, isFull: true), card.Bounds)));
        _blocks = Layer(CanvasLayout.Clusters.Select(cluster => (Block(cluster), cluster.Bounds)));
        _layers = [_frames, _titles, _details, _blocks];
        Children.AddRange([.. _layers, new Canvas { Children = { _ring } }]);
        _details.PropertyChanged += LayerChanged;
        _blocks.PropertyChanged += LayerChanged;
    }

    /// <summary>The card the arrow keys start from, ringed, or its cluster while the blocks show.</summary>
    public CanvasCard? Current
    {
        get => _current;
        set
        {
            _current = value;
            ShowRing();
        }
    }

    #region snippet CanvasLevels
    /// <summary>Has the zoom choose the level: the blocks and the full cards fade over the titles, and snap under reduced motion.</summary>
    public void FollowZoom(MotionValue zoom)
    {
        Follow.Bind(_blocks, OpacityProperty, zoom.Map(scale => scale < CardsFrom ? 1 : 0), s_fade);
        Follow.Bind(_details, OpacityProperty, zoom.Map(scale => scale < DetailsFrom ? 0 : 1), s_fade);
        Follow.Bind(_ring, Shape.StrokeThicknessProperty, zoom.Map(scale => 2 / scale));
        ShowLayers();
    }

    private void LayerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == OpacityProperty)
            ShowLayers();
    }

    private void ShowLayers()
    {
        _blocks.IsVisible = _blocks.Opacity > 0;
        _details.IsVisible = _details.Opacity > 0;
        // What a layer over them hides in full is not drawn.
        _frames.IsVisible = _blocks.Opacity < 1;
        _titles.IsVisible = _frames.IsVisible && _details.Opacity < 1;
        ShowRing();
        Cull(_view);
    }
    #endregion

    private void ShowRing()
    {
        _ring.IsVisible = _current != null;
        if (_current != null)
            Place(_ring, _titles.IsVisible || _details.IsVisible ? _current.Bounds : _current.Cluster.Bounds);
    }

    #region snippet CanvasCull
    /// <summary>Shows what <paramref name="view"/>, in board coordinates, touches on the layers that show.</summary>
    public void Cull(Rect view)
    {
        _view = view;
        foreach (var layer in _layers)
        {
            if (!layer.IsVisible)
                continue;
            foreach (var child in layer.Children)
                child.IsVisible = view.Intersects(new Rect(Canvas.GetLeft(child), Canvas.GetTop(child), child.Width, child.Height));
        }
    }
    #endregion

    private static Canvas Layer(IEnumerable<(Control Control, Rect Bounds)> items)
    {
        // Nothing shows until there is a zoom to choose the level by.
        var layer = new Canvas { IsVisible = false };
        foreach (var (control, bounds) in items)
        {
            Place(control, bounds);
            control.IsVisible = false;
            layer.Children.Add(control);
        }
        return layer;
    }

    private static void Place(Control control, Rect bounds)
    {
        Canvas.SetLeft(control, bounds.X);
        Canvas.SetTop(control, bounds.Y);
        (control.Width, control.Height) = bounds.Size;
    }

    private static Control Frame(CanvasCluster cluster) => new Border
    {
        CornerRadius = new(28),
        Background = new ImmutableSolidColorBrush(cluster.Fill.Color, .12),
        Child = new TextBlock
        {
            Text = cluster.Name, FontSize = 56, FontWeight = FontWeight.SemiBold, Foreground = cluster.Fill, Margin = new(36, 12),
        },
    };

    private static Control Block(CanvasCluster cluster) => new Border
    {
        CornerRadius = new(28),
        Background = cluster.Fill,
        Child = new TextBlock
        {
            Text = cluster.Name, FontSize = 230, FontWeight = FontWeight.SemiBold, Foreground = Palette.Background,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        },
    };
}
