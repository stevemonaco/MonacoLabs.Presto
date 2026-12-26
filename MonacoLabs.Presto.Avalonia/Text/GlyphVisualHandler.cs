using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering.Composition;

namespace MonacoLabs.Presto.Text;

/// <summary>A glyph cluster cut from a shaped run, kept in the run's space so that it is drawn exactly as the whole run draws it.</summary>
/// <param name="Glyphs">The cluster's glyphs, at their place in the run, to draw on the UI thread.</param>
/// <param name="Run">The same glyphs to draw on the render thread.</param>
/// <param name="Origin">The run's top left in the control.</param>
/// <param name="Ink">The box the cluster's ink fills, in the run's space.</param>
/// <param name="BrushArea">The box a text block maps the run's brush over, in the run's space.</param>
internal sealed record GlyphDrawing(GlyphRun Glyphs, IImmutableGlyphRunReference Run, Point Origin, Rect Ink, Rect BrushArea)
{
    public void Dispose()
    {
        Glyphs.Dispose();
        Run.Dispose();
    }

    /// <summary><paramref name="brush"/> with a gradient fixed where it lies over the whole run instead of over this cluster.</summary>
    public IImmutableBrush? Map(IImmutableBrush? brush)
    {
        if (brush is not IGradientBrush gradient)
            return brush;
        ImmutableGradientStop[] stops = [.. gradient.GradientStops.Select(stop => new ImmutableGradientStop(stop.Offset, stop.Color))];
        var (transform, origin) = (new ImmutableTransform(Transform(gradient)), new RelativePoint(0, 0, RelativeUnit.Absolute));
        return gradient switch
        {
            ILinearGradientBrush linear => new ImmutableLinearGradientBrush(
                stops, linear.Opacity, transform, origin, linear.SpreadMethod, Fix(linear.StartPoint), Fix(linear.EndPoint)),
            IRadialGradientBrush radial => new ImmutableRadialGradientBrush(
                stops, radial.Opacity, transform, origin, radial.SpreadMethod, Fix(radial.Center), Fix(radial.GradientOrigin),
                new RelativeScalar(radial.RadiusX.ToValue(BrushArea.Width), RelativeUnit.Absolute),
                new RelativeScalar(radial.RadiusY.ToValue(BrushArea.Height), RelativeUnit.Absolute)),
            IConicGradientBrush conic => new ImmutableConicGradientBrush(
                stops, conic.Opacity, transform, origin, conic.SpreadMethod, Fix(conic.Center), conic.Angle),
            _ => brush,
        };
    }

    private RelativePoint Fix(RelativePoint point) => new(point.ToPixels(BrushArea), RelativeUnit.Absolute);

    // Avalonia applies the relative transform in the unit square of the painted area, then the absolute one about its origin.
    private Matrix Transform(IGradientBrush brush)
    {
        var matrix = Matrix.Identity;
        if (brush.RelativeTransform is { } relative && BrushArea is { Width: > 0, Height: > 0 })
        {
            var square = Matrix.CreateScale(BrushArea.Width, BrushArea.Height) * Matrix.CreateTranslation(BrushArea.Position);
            matrix = square.Invert() * relative.Value * square;
        }
        if (brush.Transform is { } absolute)
        {
            var origin = Matrix.CreateTranslation(brush.TransformOrigin.ToPixels(BrushArea));
            matrix *= origin.Invert() * absolute.Value * origin;
        }
        return matrix;
    }
}

/// <summary>Draws one glyph cluster of a <see cref="Controls.AnimatedText"/> on the render thread.</summary>
internal sealed class GlyphVisualHandler(GlyphDrawing drawing, Matrix skew, IImmutableBrush? brush) : CompositionCustomVisualHandler
{
    private (Matrix Skew, IImmutableBrush? Brush) _next = (skew, brush);
    private Matrix _skew;
    private IImmutableBrush? _unmapped;
    private IImmutableBrush? _brush;
    private GlyphPlayback? _playback;

    /// <summary>
    /// Draws skewed by <paramref name="skew"/> and in <paramref name="brush"/> from the next frame on, or as <paramref name="playback"/>
    /// has them frame by frame until it ends; call it on the render thread.
    /// </summary>
    public void Draw(Matrix skew, IImmutableBrush? brush, GlyphPlayback? playback)
    {
        _playback = playback;
        if (playback is null)
            Draw(skew, brush);
        else
            OnAnimationFrameUpdate();
    }

    public override void OnAnimationFrameUpdate()
    {
        if (_playback is not { } playback)
            return;
        Draw(playback.SkewAt(CompositionNow), playback.BrushAt(CompositionNow));
        if (playback.EndsBy(CompositionNow))
            _playback = null;
        else
            RegisterForNextAnimationFrameUpdate();
    }

    public override Rect GetRenderBounds()
    {
        // The compositor reads the bounds a frame after a message, and what is drawn has to change with them or be cut off by the old ones.
        (_skew, var brush) = _next;
        if (!ReferenceEquals(brush, _unmapped))
            (_unmapped, _brush) = (brush, drawing.Map(brush));
        return drawing.Ink.Translate(drawing.Origin).TransformToAABB(_skew);
    }

    private void Draw(Matrix skew, IImmutableBrush? brush)
    {
        if (_next == (skew, brush))
            return;
        _next = (skew, brush);
        Invalidate();
    }

    public override void OnRender(ImmediateDrawingContext context)
    {
        if (_brush is null)
            return;
        using (context.PushPreTransform(Matrix.CreateTranslation(drawing.Origin) * _skew))
            context.DrawGlyphRun(_brush, drawing.Run);
    }
}

/// <summary>What one frame changed in how glyphs are drawn, filled on the UI thread and then handed to the render thread in one message.</summary>
internal sealed class GlyphChanges
{
    private readonly List<(GlyphVisualHandler Glyph, Matrix Skew, IImmutableBrush? Brush, GlyphPlayback? Playback)> _glyphs = [];
    private volatile bool _applied;

    /// <summary>Takes it back to fill again, if the render thread is done with it.</summary>
    public bool TryReuse()
    {
        if (!_applied)
            return false;
        _applied = false;
        return true;
    }

    public void Add(GlyphVisualHandler glyph, Matrix skew, IImmutableBrush? brush, GlyphPlayback? playback) => _glyphs.Add((glyph, skew, brush, playback));

    public void Apply()
    {
        foreach (var (glyph, skew, brush, playback) in _glyphs)
            glyph.Draw(skew, brush, playback);
        _glyphs.Clear();
        _applied = true;
    }
}

/// <summary>The root of a <see cref="Controls.AnimatedText"/>'s visuals: runs each <see cref="Action"/> sent to it on the render thread, so one message reaches every glyph.</summary>
internal sealed class GlyphRootHandler : CompositionCustomVisualHandler
{
    public override void OnMessage(object message) => ((Action)message)();

    public override void OnRender(ImmediateDrawingContext context)
    {
    }
}
