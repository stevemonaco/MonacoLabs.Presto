using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Core;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// A line between two controls that stays attached while either moves, by layout, a transform, a drag or a layout transition.
/// Place it in a panel over or under the controls it joins; it takes no room there and no hits. <see cref="Pulse"/> and
/// <see cref="Flow"/> send light along it.
/// </summary>
/// <remarks>The <c>Draw</c> shorthand animates the visible part of the line, as it does a <see cref="Shape"/>'s stroke. While either end is hidden or detached, nothing is drawn.</remarks>
public sealed class Connector : Control, IDrawnLine
{
    // In DIPs, and DIPs per second.
    private const double PulseLength = 80;
    private const double FlowSpacing = 160;
    private const double FlowSpeed = 80;
    private const double DashLength = 8;
    // Keeps a line stretched out of all proportion from costing a comet for each step along it.
    private const int MaxFlowPulses = 256;

    /// <summary>The control the line starts at.</summary>
    public static readonly StyledProperty<Control?> FromProperty =
        AvaloniaProperty.Register<Connector, Control?>(nameof(From));

    /// <summary>The control the line ends at.</summary>
    public static readonly StyledProperty<Control?> ToProperty =
        AvaloniaProperty.Register<Connector, Control?>(nameof(To));

    /// <summary>The side of <see cref="From"/> the line leaves from; the one facing <see cref="To"/> by default.</summary>
    public static readonly StyledProperty<ConnectorSide> FromSideProperty =
        AvaloniaProperty.Register<Connector, ConnectorSide>(nameof(FromSide));

    /// <summary>The side of <see cref="To"/> the line arrives at; the one facing <see cref="From"/> by default.</summary>
    public static readonly StyledProperty<ConnectorSide> ToSideProperty =
        AvaloniaProperty.Register<Connector, ConnectorSide>(nameof(ToSide));

    /// <summary>The course of the line; <see cref="ConnectorShape.Curve"/> by default.</summary>
    public static readonly StyledProperty<ConnectorShape> ShapeProperty =
        AvaloniaProperty.Register<Connector, ConnectorShape>(nameof(Shape), ConnectorShape.Curve);

    /// <summary>How far a <see cref="ConnectorShape.Curve"/> runs out of each side, as a fraction of the distance between the ends; .5 by default, and 0 is a straight line.</summary>
    public static readonly StyledProperty<double> CurvatureProperty =
        AvaloniaProperty.Register<Connector, double>(nameof(Curvature), .5);

    /// <summary>The brush of the line; gray by default.</summary>
    public static readonly StyledProperty<IBrush?> StrokeProperty =
        Avalonia.Controls.Shapes.Shape.StrokeProperty.AddOwner<Connector>(new(new Optional<IBrush?>(Brushes.Gray)));

    /// <summary>The thickness of the line; 2 by default.</summary>
    public static readonly StyledProperty<double> StrokeThicknessProperty =
        Avalonia.Controls.Shapes.Shape.StrokeThicknessProperty.AddOwner<Connector>(new(2));

    /// <summary>The color of the pulses of a <see cref="Flow"/>, and of a <see cref="Pulse"/> given none; deep sky blue by default.</summary>
    public static readonly StyledProperty<Color> PulseColorProperty =
        AvaloniaProperty.Register<Connector, Color>(nameof(PulseColor), Colors.DeepSkyBlue);

    /// <summary>The steady stream along the line; <see cref="ConnectorFlow.None"/> by default. Under reduced motion its dashes stand still and its pulses are not shown.</summary>
    public static readonly StyledProperty<ConnectorFlow> FlowProperty =
        AvaloniaProperty.Register<Connector, ConnectorFlow>(nameof(Flow));

    private readonly ConnectorGeometry _line = new();
    private readonly List<Point> _drawnPoints = [];
    private readonly List<RunningPulse> _pulses = [];
    private readonly List<Point> _slice = [];
    private readonly List<ScenePoint> _lightPoints = [];
    private readonly List<SceneLine> _lightLines = [];
    private Timer? _flow;
    private Engine? _engine;
    private ConnectorEnd? _from;
    private ConnectorEnd? _to;
    private StreamGeometry? _geometry;
    private Pen? _pen;

    static Connector()
    {
        IsHitTestVisibleProperty.OverrideDefaultValue<Connector>(false);
        AffectsRender<Connector>(FromProperty, ToProperty, FromSideProperty, ToSideProperty, ShapeProperty, CurvatureProperty, StrokeProperty, StrokeThicknessProperty, PulseColorProperty, FlowProperty);
    }

    /// <inheritdoc cref="FromProperty"/>
    public Control? From
    {
        get => GetValue(FromProperty);
        set => SetValue(FromProperty, value);
    }

    /// <inheritdoc cref="ToProperty"/>
    public Control? To
    {
        get => GetValue(ToProperty);
        set => SetValue(ToProperty, value);
    }

    /// <inheritdoc cref="FromSideProperty"/>
    public ConnectorSide FromSide
    {
        get => GetValue(FromSideProperty);
        set => SetValue(FromSideProperty, value);
    }

    /// <inheritdoc cref="ToSideProperty"/>
    public ConnectorSide ToSide
    {
        get => GetValue(ToSideProperty);
        set => SetValue(ToSideProperty, value);
    }

    /// <inheritdoc cref="ShapeProperty"/>
    public ConnectorShape Shape
    {
        get => GetValue(ShapeProperty);
        set => SetValue(ShapeProperty, value);
    }

    /// <inheritdoc cref="CurvatureProperty"/>
    public double Curvature
    {
        get => GetValue(CurvatureProperty);
        set => SetValue(CurvatureProperty, value);
    }

    /// <inheritdoc cref="StrokeProperty"/>
    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <inheritdoc cref="StrokeThicknessProperty"/>
    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    /// <inheritdoc cref="PulseColorProperty"/>
    public Color PulseColor
    {
        get => GetValue(PulseColorProperty);
        set => SetValue(PulseColorProperty, value);
    }

    /// <inheritdoc cref="FlowProperty"/>
    public ConnectorFlow Flow
    {
        get => GetValue(FlowProperty);
        set => SetValue(FlowProperty, value);
    }

    (double Start, double End)? IDrawnLine.Drawn
    {
        get => Drawn;
        set => Drawn = value;
    }

    /// <summary>The slice <c>Draw</c> last applied, as fractions of the line, or null for a line never drawn, which shows whole.</summary>
    internal (double Start, double End)? Drawn
    {
        get;
        set
        {
            if (field == value)
                return;
            field = value;
            _geometry = null;
            InvalidateVisual();
        }
    }

    /// <summary>The part of the line drawn in the last rendered frame, empty when there was none.</summary>
    internal IReadOnlyList<Point> DrawnPoints => _drawnPoints;

    /// <summary>The points of the light drawn over the line in the last rendered frame.</summary>
    internal IReadOnlyList<ScenePoint> LightPoints => _lightPoints;

    private bool IsSeen => this.IsAttachedToVisualTree() && IsEffectivelyVisible;

    /// <summary>
    /// Sends one comet of light along the line, from <see cref="From"/> to <see cref="To"/>. Await the timer it returns, cancel it, or give it
    /// to a timeline's <c>Sync</c>; it completes once the tail has reached the end.
    /// </summary>
    /// <param name="color">The color of the light; <see cref="PulseColor"/> when null.</param>
    /// <param name="length">The length of the comet from head to tail, in DIPs.</param>
    /// <param name="duration">How long the comet takes for the whole line, whatever its length; one second when null.</param>
    /// <param name="ease">Eases the way along the line; an even speed when null.</param>
    /// <remarks>
    /// A playing pulse completes at once when the connector is detached or hidden. One started under reduced motion lights the whole
    /// line and fades instead.
    /// </remarks>
    public Timer Pulse(Color? color = null, double length = PulseLength, double? duration = null, EaseValue? ease = null)
    {
        var timer = Presto.CreateTimer(new TimerParams { Duration = duration ?? Constants.K * Globals.TimeScale, Autoplay = false });
        var pulse = new RunningPulse(timer, color, length, ease?.Resolve(this, 0, 1, out _) ?? Eases.None, Engine.Current.Defaults.ReducedMotion);
        // A timeline drives the timer by seeks, which OnUpdate does not report at the start.
        timer.ProgressValue.Changed += _ => Follow(pulse);
        timer._onStateChanged = _ => Follow(pulse);
        timer.Resume();
        if (!IsSeen)
            EndUnseenPulses();
        return timer;
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        _lightPoints.Clear();
        _lightLines.Clear();
        if (_from?.Measure() is not { } from || _to?.Measure() is not { } to)
        {
            _drawnPoints.Clear();
            _geometry = null;
            _flow?.Pause();
            return;
        }
        if (_line.Update(from, to, FromSide, ToSide, Shape, Curvature) || _geometry is null)
            _geometry = Build();

        var still = Engine.Current.Defaults.ReducedMotion;
        RunFlow(Flow != ConnectorFlow.None && !still && _drawnPoints.Count > 0 && IsEffectivelyVisible);
        // Speed is DIPs per second, so seconds mode does not rescale it.
        var travel = (_flow?.CurrentTime ?? 0) / (Constants.K * Globals.TimeScale) * FlowSpeed;

        var thickness = Math.Max(StrokeThickness, 0);
        var dashed = Flow == ConnectorFlow.Dashes && thickness > 0;
        _pen ??= new Pen(Stroke, thickness, dashed ? new DashStyle([DashLength / thickness, DashLength / thickness], 0) : null, lineJoin: PenLineJoin.Round);
        // Counted from the start of the line, so the dashes stay put while Draw moves the start of the slice.
        if (_pen.DashStyle is DashStyle dashes)
            dashes.Offset = (DrawnSpan().Start - travel) % (2 * DashLength) / thickness;
        context.DrawGeometry(null, _pen, _geometry);

        if (Flow == ConnectorFlow.Pulses && !still)
        {
            for (var i = 0; i < MaxFlowPulses; i++)
            {
                var head = (travel % FlowSpacing) + (i * FlowSpacing);
                if (head >= _line.Length + PulseLength)
                    break;
                AddLight(head - PulseLength, head, PulseColor);
            }
        }
        foreach (var pulse in _pulses)
        {
            var progress = pulse.Ease(pulse.Timer.IterationProgress);
            var head = progress * (_line.Length + pulse.Length);
            if (pulse.Whole)
                AddLight(0, _line.Length, pulse.Color ?? PulseColor, 1 - progress);
            else
                AddLight(head - pulse.Length, head, pulse.Color ?? PulseColor);
        }
        if (_lightLines.Count > 0)
            context.Custom(new ConnectorLightDrawOperation([.. _lightPoints], [.. _lightLines]));
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Attach(ref _from, From);
        Attach(ref _to, To);
        Animate.AddVisibilityHandler(this, OnVisibilityChanged);
        _engine = ReducedMotionFollowers.Add(InvalidateVisual);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Attach(ref _from, null);
        Attach(ref _to, null);
        Animate.RemoveVisibilityHandler(this, OnVisibilityChanged);
        ReducedMotionFollowers.Remove(_engine!, InvalidateVisual);
        _flow?.Pause();
        EndUnseenPulses();
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == StrokeProperty || change.Property == StrokeThicknessProperty || change.Property == FlowProperty)
            _pen = null;
        else if (change.Property == FromProperty && this.IsAttachedToVisualTree())
            Attach(ref _from, From);
        else if (change.Property == ToProperty && this.IsAttachedToVisualTree())
            Attach(ref _to, To);
    }

    private void Attach(ref ConnectorEnd? end, Control? control)
    {
        end?.Dispose();
        end = control is null ? null : new ConnectorEnd(control, this);
    }

    private void OnVisibilityChanged(object? sender, EventArgs e)
    {
        if (IsEffectivelyVisible)
        {
            InvalidateVisual();
            return;
        }
        _flow?.Pause();
        EndUnseenPulses();
    }

    private void RunFlow(bool flows)
    {
        if (!flows)
        {
            _flow?.Pause();
            return;
        }
        _flow ??= Presto.CreateTimer(new TimerParams { Duration = Constants.MaxValue, Autoplay = false, OnUpdate = _ => InvalidateVisual() });
        _flow.Resume();
    }

    private void Follow(RunningPulse pulse)
    {
        var timer = pulse.Timer;
        if (timer.Canceled || timer.Completed || (timer.Paused && timer.Progress == 0))
            _pulses.Remove(pulse);
        else if (!_pulses.Contains(pulse))
            _pulses.Add(pulse);
        InvalidateVisual();
    }

    // Send priority: after a move to another parent or a hide and show in one turn has settled, before layout and render.
    private void EndUnseenPulses() => Dispatcher.UIThread.Post(() =>
    {
        if (IsSeen)
            return;
        foreach (var pulse in _pulses.ToArray())
        {
            // A paused one waits for whoever paused it, such as the timeline that seeks it.
            if (!pulse.Timer.Paused)
                pulse.Timer.Complete();
        }
    }, DispatcherPriority.Send);

    private (double Start, double End) DrawnSpan()
    {
        var (start, end) = Drawn ?? (0, 1);
        return (Math.Clamp(Math.Min(start, end), 0, 1) * _line.Length, Math.Clamp(Math.Max(start, end), 0, 1) * _line.Length);
    }

    // The drawn part of the line between two distances: a comet that tapers and fades toward its tail, or an even glow over the stroke.
    private void AddLight(double tail, double head, Color color, double? glow = null)
    {
        var (start, end) = DrawnSpan();
        var at = Math.Max(tail, start);
        _line.Slice(at, Math.Max(at, Math.Min(head, end)), _slice);
        if (_slice.Count == 0)
            return;
        _lightLines.Add(new(_lightPoints.Count, _slice.Count, color));
        for (var i = 0; i < _slice.Count; i++)
        {
            if (i > 0)
                at += Point.Distance(_slice[i - 1], _slice[i]);
            var share = glow ?? (at - tail) / (head - tail);
            _lightPoints.Add(new(_slice[i], StrokeThickness * (glow is null ? 2 * share : 1), share));
        }
    }

    private StreamGeometry Build()
    {
        var (start, end) = DrawnSpan();
        _line.Slice(start, end, _drawnPoints);
        var geometry = new StreamGeometry();
        if (_drawnPoints.Count == 0)
            return geometry;
        using var path = geometry.Open();
        path.BeginFigure(_drawnPoints[0], isFilled: false);
        for (var i = 1; i < _drawnPoints.Count; i++)
            path.LineTo(_drawnPoints[i]);
        path.EndFigure(isClosed: false);
        return geometry;
    }

    private sealed record RunningPulse(Timer Timer, Color? Color, double Length, Ease Ease, bool Whole);
}
