using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Diagnostics;

namespace MonacoLabs.Presto.Draggables;

/// <summary>What a <see cref="DraggableParams.Carry"/> drags instead of its source, which it dims while it is out.</summary>
internal sealed class CarriedCopy(DragCarry carry)
{
    private Bitmap? _snapshot;
    private IDisposable? _dimmed;
    private Animation? _fade;

    /// <summary>Holds the copy, in the overlay layer only while one is out.</summary>
    /// <remarks>Unrounded, as the copy stands exactly where a scaled parent draws its source.</remarks>
    public Canvas Host { get; } = new() { IsHitTestVisible = false, UseLayoutRounding = false };

    public Control? Source { get; private set; }

    public object? Item { get; private set; }

    public bool IsFading => _fade is not null;

    public bool Place(Control source)
    {
        if (TopLevel.GetTopLevel(source) is not { } top || OverlayLayer.GetOverlayLayer(top) is not { } layer)
            return false;
        Source = source;
        Item = source.DataContext;
        var toLayer = OverlayLayers.ToLayer(source, layer)!.Value;
        var drawn = new Rect(source.Bounds.Size).TransformToAABB(toLayer);
        var mirrored = source.FlowDirection == FlowDirection.RightToLeft;
        Control? content;
        if (carry.ContentTemplate is { } template)
        {
            content = template.Build(Item);
            // A source that ignores its direction, such as a text block, is not mirrored, but the content in its place is.
            toLayer = OverlayLayers.Mirror(mirrored != OverlayLayers.IsMirrored(source), source.Bounds.Width) * toLayer;
        }
        else
        {
            var image = Snapshots.Snapshot(source, top.RenderScaling);
            _snapshot = (Bitmap)image.Source!;
            // The image carries the source's own transform, which acts in its parent's direction.
            var parent = source.GetVisualParent()!;
            toLayer = Matrix.CreateTranslation(source.Bounds.Position) * OverlayLayers.ToLayer(parent, layer)!.Value;
            mirrored = OverlayLayers.IsMirrored(parent);
            (image.HorizontalAlignment, image.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
            content = image;
        }
        Host.Children.Add(new Decorator
        {
            Width = source.Bounds.Width,
            Height = source.Bounds.Height,
            UseLayoutRounding = true,
            DataContext = Item,
            Child = content,
            RenderTransformOrigin = RelativePoint.TopLeft,
            RenderTransform = new MatrixTransform(toLayer * Matrix.CreateTranslation(-drawn.X, -drawn.Y) * OverlayLayers.Mirror(mirrored, drawn.Width)),
        });
        Host.FlowDirection = mirrored ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        (Host.Width, Host.Height) = (drawn.Width, drawn.Height);
        // A margin rather than Canvas.Left and Top, which an axis may be mapped to.
        Host.Margin = new Thickness(drawn.X, drawn.Y, 0, 0);
        layer.Children.Add(Host);
        // The first zone hit test comes before the next layout pass.
        Host.UpdateLayout();
        if (carry.SourceOpacity != 1)
        {
            _dimmed = source.SetValue(Visual.OpacityProperty, carry.SourceOpacity, BindingPriority.Animation);
            source.DataContextChanged += HandleSourceItemChanged;
        }
        return true;
    }

    public void Fade(Action onFaded)
    {
        using var origin = PrestoDiagnostics.Origin("Draggable");
        _fade = Presto.Animate(Host, new AnimationParams
        {
            ["Opacity"] = 0,
            Duration = Recipes.Tokens.Short,
            Ease = Recipes.Tokens.Ease,
            OnComplete = _ => onFaded(),
            IsReducedMotion = true,
        });
    }

    public void EndFade()
    {
        _fade?.Revert();
        _fade = null;
    }

    public void Remove()
    {
        (Host.Parent as OverlayLayer)?.Children.Remove(Host);
        Host.Children.Clear();
        _snapshot?.Dispose();
        _snapshot = null;
        Undim();
    }

    private void HandleSourceItemChanged(object? sender, EventArgs e)
    {
        if (!Equals(Source!.DataContext, Item))
            Undim();
    }

    private void Undim()
    {
        if (_dimmed is null)
            return;
        Source!.DataContextChanged -= HandleSourceItemChanged;
        _dimmed.Dispose();
        _dimmed = null;
    }
}
