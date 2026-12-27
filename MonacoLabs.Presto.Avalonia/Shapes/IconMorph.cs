using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Text;
using MonacoLabs.Presto.Values;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto.Shapes;

/// <summary>
/// The morph behind <see cref="Recipes.MorphIcon"/>: draws a path anywhere between two icons, exactly the icon at either end,
/// and hands the path back when it is done.
/// </summary>
/// <remarks>
/// A filled icon, or a stroked one with several figures, morphs as paired contours, the stroked one through the outline its
/// pen draws. A stroke between two single figures stays a stroke.
/// </remarks>
internal sealed class IconMorph : IMemberTarget
{
    // An icon is drawn far smaller than display text, so it is cut finer than MorphTo's defaults: relative to its box.
    private const double SegmentsPerBox = 64;
    private const double PointsPerBox = 48;

    private static readonly ConditionalWeakTable<Path, IconMorph> Running = new();
    // The icon a permanent morph left on a path, with the box it was fitted into and the icon the path had first.
    private static readonly ConditionalWeakTable<Path, Landed> Landings = new();

    private static readonly Dictionary<string, IPropertyAccessor> s_members = new()
    {
        [nameof(Progress)] = ObjectTargetAdapter.MemberAccessor.Of<IconMorph, double>(morph => morph.Progress, (morph, value) => morph.Progress = value),
    };

    private readonly Path _path;
    private readonly Geometry _from;
    private readonly Geometry _to;
    private readonly Geometry _requested;
    private readonly Rect _box;
    private readonly Geometry _first;
    private readonly List<(Point[] From, Point[] To)>? _pairs;
    private readonly bool _closed;
    private readonly IBrush? _ink;
    private AnimatedValue<Geometry?>? _data;
    private IDisposable? _fill;
    private IDisposable? _stroke;
    private Animation? _animation;
    // The icon the path has under the morph, as far as the morph set it.
    private Geometry _resting;
    private double _progress;
    private bool _ended;

    private IconMorph(Path path, Geometry from, Geometry requested, bool fit, Landed? landed)
    {
        _path = path;
        _from = _resting = from;
        _requested = requested;
        _box = landed?.Box ?? from.Bounds;
        _first = landed?.First ?? from;
        _to = !fit || ReferenceEquals(requested, _first) ? requested : Fit(requested, _box);

        var size = Math.Max(Math.Max(_box.Width, _box.Height), 1e-3);
        var (segment, precision) = (size / SegmentsPerBox, PointsPerBox / size);
        if (GlyphContours.From(_from, segment)?.Contours is not { } a || GlyphContours.From(_to, segment)?.Contours is not { } b)
            return;
        _closed = path.Fill != null || a.Length > 1 || b.Length > 1;
        if (!_closed)
        {
            if (_from.ContourLength > 0 && _to.ContourLength > 0)
                _pairs = [Polylines(_from, _to, precision)];
            return;
        }
        if (path.Fill == null)
        {
            _ink = path.Stroke;
            var pen = new Pen(path.Stroke, path.StrokeThickness, null, path.StrokeLineCap, path.StrokeJoin, path.StrokeMiterLimit);
            a = GlyphContours.From(_from.GetWidenedGeometry(pen), segment)?.Contours ?? a;
            b = GlyphContours.From(_to.GetWidenedGeometry(pen), segment)?.Contours ?? b;
        }
        if (a.Length > 0 && b.Length > 0)
            _pairs = ContourMorph.Pairs(a, b, precision);
    }

    public double Progress
    {
        get => _progress;
        set
        {
            _progress = value;
            Draw();
            if (!_ended)
                return;
            // Replayed, or reverted after its end: it lets go again, at once when reverted.
            _ended = false;
            FinishWith(_animation!);
        }
    }

    IReadOnlyDictionary<string, IPropertyAccessor> IMemberTarget.Members => s_members;

    public static Animation Play(Path path, Geometry to, double? hold, bool fit, double duration, EaseValue ease)
    {
        PrestoAvalonia.EnsureInitialized();
        IconMorph morph;
        var end = 1d;
        if (Running.TryGetValue(path, out var running) && (ReferenceEquals(to, running._requested) || ReferenceEquals(to, running._from)))
        {
            // The same two icons: carry on from where the morph stands.
            var dropped = running._animation!;
            running._animation = null;
            dropped.Cancel();
            morph = running;
            end = ReferenceEquals(to, running._requested) ? 1 : 0;
        }
        else
        {
            running?._animation!.Complete();
            var landed = Landings.TryGetValue(path, out var last) && ReferenceEquals(last.Shown, path.Data) ? last : null;
            if (path.Data is not { } from)
                path.SetCurrentValue(Path.DataProperty, from = to);
            morph = new IconMorph(path, from, to, fit, landed);
            Running.AddOrUpdate(path, morph);
            path.DetachedFromVisualTree += morph.HandleDetached;
        }
        return morph.Run(end, hold, duration, ease);
    }

    private Animation Run(double end, double? hold, double duration, EaseValue ease)
    {
        if (Engine.Current.Defaults.ReducedMotion)
            duration = 0;
        var there = duration * Math.Abs(end - _progress);
        var parameters = Presto.Build()
            .Property(nameof(Progress), k =>
            {
                k.To(end, duration: there, ease: ease);
                if (hold is { } held)
                    k.To(1 - end, duration: duration, delay: held, ease: ease);
            })
            .Autoplay(true)
            .OnComplete(Finish)
            .ToParams();
        // Its reduced form already, so ReduceAll does not cut the hold.
        _animation = Presto.Animate(this, parameters with { IsReducedMotion = true });
        FinishWith(_animation);
        if (!_path.IsAttachedToVisualTree())
            _animation.Complete();
        return _animation;
    }

    private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs e) => _animation?.Complete();

    private void Draw()
    {
        var between = _progress is > 0 and < 1 && _pairs != null;
        if (_ink != null)
        {
            if (between)
            {
                _fill ??= _path.SetValue(Avalonia.Controls.Shapes.Shape.FillProperty, _ink, Avalonia.Data.BindingPriority.Animation);
                _stroke ??= _path.SetValue(Avalonia.Controls.Shapes.Shape.StrokeProperty, null, Avalonia.Data.BindingPriority.Animation);
            }
            else
            {
                ReleasePaint();
            }
        }
        _data ??= new AnimatedValue<Geometry?>(_path, Path.DataProperty);
        _data.Push(between ? Between(_progress) : _progress < .5 ? _from : _to);
    }

    private StreamGeometry Between(double progress)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        if (_closed)
            context.SetFillRule(FillRule.NonZero);
        foreach (var (from, to) in _pairs!)
        {
            for (var i = 0; i < from.Length; i++)
            {
                var point = from[i] + ((to[i] - from[i]) * progress);
                if (i == 0)
                    context.BeginFigure(point, true);
                else
                    context.LineTo(point);
            }
            context.EndFigure(_closed);
        }
        return geometry;
    }

    private void FinishWith(Animation animation) => animation.WhenEnded(() => Finish(animation));

    private void Finish(Timer animation)
    {
        // An animation the morph carried on from does not end the run of the next.
        if (_ended || animation != _animation)
            return;
        _ended = true;
        _path.DetachedFromVisualTree -= HandleDetached;
        if (Running.TryGetValue(_path, out var running) && running == this)
            Running.Remove(_path);
        ReleasePaint();
        // Released first: a current value set over the hold would keep a binding's later values out.
        _data?.Dispose();
        _data = null;
        var nearer = _progress > .5 ? _to : _from;
        // Data set by the app meanwhile wins over the icon morphed to.
        if (ReferenceEquals(nearer, _resting) || !ReferenceEquals(_path.Data, _resting))
            return;
        _resting = nearer;
        _path.SetCurrentValue(Path.DataProperty, nearer);
        Landings.AddOrUpdate(_path, new Landed(nearer, _box, _first));
    }

    private void ReleasePaint()
    {
        _fill?.Dispose();
        _stroke?.Dispose();
        _fill = _stroke = null;
    }

    private static Geometry Fit(Geometry geometry, Rect box)
    {
        var bounds = geometry.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0 || box.Width <= 0 || box.Height <= 0)
            return geometry;
        var scale = Math.Min(box.Width / bounds.Width, box.Height / bounds.Height);
        var fitted = geometry.Clone();
        fitted.Transform = new MatrixTransform((geometry.Transform?.Value ?? Matrix.Identity)
            * Matrix.CreateTranslation(-bounds.Center.X, -bounds.Center.Y) * Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(box.Center.X, box.Center.Y));
        return fitted;
    }

    private static (Point[] From, Point[] To) Polylines(Geometry from, Geometry to, double precision)
    {
        var count = GeometryCodec.PointCount(Math.Max(from.ContourLength, to.ContourLength), precision);
        return (Sample(from, count), Sample(to, count));

        static Point[] Sample(Geometry geometry, int count)
        {
            var (points, length) = (new Point[count], geometry.ContourLength);
            for (var i = 0; i < count; i++)
                geometry.TryGetPointAtDistance(length * i / (count - 1), out points[i]);
            return points;
        }
    }

    private sealed record Landed(Geometry Shown, Rect Box, Geometry First);
}
