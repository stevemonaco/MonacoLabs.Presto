using System.Numerics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using Timer = MonacoLabs.Presto.Timer;
using Vector = Avalonia.Vector;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// A dotted globe with orders flying over it, on the render thread. Orders are structs in fixed pools whose progress is read off
/// the clock; Presto animates only the few things on the <see cref="Rig"/> and the pulses of the fulfillment centers.
/// </summary>
public sealed class GlobeScene : CompositorScene
{
    // About 6 000 and 4 000 of these are on land.
    private const int DesktopDots = 20_500;
    private const int SmallHeadDots = 13_700;

    /// <summary>The slow turn of a globe left alone, in degrees a second.</summary>
    public const double IdleSpin = 5;

    /// <summary>How long a globe let go rests before its slow turn comes back, in milliseconds.</summary>
    internal const double RestBeforeSpin = 4000;

    internal const double FlightTime = 1400;
    internal const double PlaceZoom = 1.2;
    internal const double DiscShare = .4;
    internal const double OrderHeight = .55;
    internal const int MaxTrips = 176;
    internal const int MaxGlints = 2048;

    private const double ShipmentHeight = .22;
    private const double OrderTail = .45;
    private const double ShipmentTail = .2;
    private const double RingLife = 900;
    private const double RingAngle = .075;
    private const double PulseAngle = .12;
    private const double GlintLife = 700;
    private const double GlintSpread = .09;
    private const double WaveFront = .25;
    private const double HaloReach = 1.3;
    private const int ArcPoints = 28;
    private const int RingPoints = 33;
    private const int Levels = 32;
    private const double MaxThrow = .72;
    private const double StaleAfterMs = 90;

    private static readonly Point Unreported = new(double.NaN, double.NaN);

    private static readonly Color Land = Palette.Accent.Color;
    private static readonly Color OrderColor = Palette.Aqua.Color;
    private static readonly Color ShipmentColor = Palette.Amber.Color;

    // The rim takes up the halo's color, so the limb is soft.
    private static readonly IImmutableBrush DiscBrush = new ImmutableRadialGradientBrush(
        [new(0, Palette.Surface.Color), new(.88, Palette.Background.Color), new(1, Palette.AccentDeep.Color)],
        radiusX: RelativeScalar.Middle, radiusY: RelativeScalar.Middle);

    private readonly GlobeGeometry _geometry = new();
    private readonly GlobeQuality _quality = new();
    private readonly Rig _rig = new();
    private readonly bool _reduced;
    private readonly Vector3[] _halfLand;
    private readonly double _halfDotSize;
    private readonly Pulse[] _pulses = [.. City.All.Where(city => city.IsFulfillmentCenter).Select(city => new Pulse(city))];
    private readonly Trip[] _trips = new Trip[MaxTrips];
    private readonly Glint[] _glints = new Glint[MaxGlints];
    private readonly IImmutableBrush?[] _haloBrushes = new IImmutableBrush?[Levels + 1];
    private readonly List<SceneDot> _dots = [];
    private readonly List<ScenePoint> _points = [];
    private readonly List<SceneLine> _lines = [];

    private Vector3[] _land;
    private double _dotSize;
    private int _nextGlint;
    private int _lineStart;
    private (ScenePoint Point, double Depth, bool Hidden) _last;
    private double _steppedAt;
    private bool _isOpen;
    private bool _halvedArcs;
    private int _frames;
    private double _windowStart;

    private readonly VelocityTracker _throwX = new();
    private readonly VelocityTracker _throwY = new();
    private Vector _dragged;
    private double _draggedAt;
    private Animation? _spin;
    private Animation? _coast;
    private Animation? _flight;
    private City? _place;
    private Point? _reported;

    static GlobeScene()
    {
        Presto.RegisterTarget<Rig>();
        Presto.RegisterTarget<Pulse>();
    }

    /// <summary>Creates the scene on the UI thread.</summary>
    /// <param name="reduced">Whether the globe is there at once and still, and every order is a glint.</param>
    public GlobeScene(bool reduced)
    {
        _reduced = reduced;
        var count = OperatingSystem.IsBrowser() || OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() ? SmallHeadDots : DesktopDots;
        (_land, _dotSize) = (GlobeGeometry.LandDots(LandMask.World, count), DotSize(count));
        (_halfLand, _halfDotSize) = (GlobeGeometry.LandDots(LandMask.World, count / 2), DotSize(count / 2));
        if (reduced)
            (_rig.Wave, _rig.Halo, _isOpen) = (1, 1, true);
        else
            _rig.Spin = IdleSpin;
    }

    /// <summary>Runs on the UI thread when frames ran long and half the dots were taken away.</summary>
    public Action? DotsHalved { get; init; }

    /// <summary>Runs on the UI thread when frames still run long with half the dots, and half the arcs should fly.</summary>
    public Action? ArcsHalved { get; init; }

    /// <summary>Runs on the UI thread twice a second with the scene's frame rate.</summary>
    public Action<double>? FpsChanged { get; init; }

    /// <summary>
    /// Runs on the UI thread when the place flown to has moved on screen, from the end of the flight on, with where it is, or null
    /// once it is behind the globe.
    /// </summary>
    public Action<City, Point?>? PlaceMoved { get; init; }

    /// <summary>Whether a drag holds the globe.</summary>
    public bool Held { get; private set; }

    internal Rig State => _rig;

    internal bool IsOpen => _isOpen;

    internal ReadOnlySpan<Vector3> LandDots => _land;

    internal int ArcCount => _trips.Count(trip => _steppedAt < trip.End);

    internal int GlintCount => _glints.Count(glint => _steppedAt < glint.End);

    internal int PulseCount => _pulses.Count(pulse => pulse.Spread < 1);

    #region snippet GlobeOpening
    /// <inheritdoc/>
    protected override void OnAttached()
    {
        Presto.CreateTimer(new TimerParams { OnUpdate = Step });
        if (_reduced)
            return;
        Presto.CreateTimeline(new TimelineParams { OnComplete = _ => _isOpen = true })
            .Add(_rig, new() { ["Wave"] = 1, Duration = 1800, Ease = Eases.InOutSine })
            .Add(_rig, new() { ["Halo"] = 1, Duration = 900, Ease = Eases.OutQuad }, "-=700");
    }
    #endregion

    #region snippet GlobeOrders
    /// <summary>Takes one frame's orders, as an array nobody writes to again.</summary>
    protected override void OnMessage(object message)
    {
        if (message is not Order[] orders)
            return;
        foreach (ref readonly var order in orders.AsSpan())
        {
            var start = Now + order.Offset;
            var free = _isOpen && !_reduced && order.HasArc ? Array.FindIndex(_trips, trip => trip.End <= Now) : -1;
            if (free >= 0)
                _trips[free] = new Trip(order, start);
            else
                AddGlint(order, start);
            if (order.Kind == OrderKind.Shipment && _isOpen && !_reduced)
                PulseFrom(order.From);
        }
    }

    private void PulseFrom(City center) => Presto.Animate(
        Array.Find(_pulses, pulse => ReferenceEquals(pulse.Center, center)),
        new() { ["Spread"] = new double[] { 0, 1 }, Duration = 1400, Ease = Eases.OutCubic });
    #endregion

    #region snippet GlobeDrag
    /// <summary>Stops the globe under the pointer; call it on the render thread.</summary>
    public void Grab()
    {
        Halt();
        Held = true;
        _dragged = default;
        _throwX.Reset();
        _throwY.Reset();
        _throwX.Add(0, Now);
        _throwY.Add(0, Now);
    }

    /// <summary>Turns the held globe so that the point under the pointer goes with it; call it on the render thread.</summary>
    public void Drag(Point from, Point to)
    {
        if (!Held)
            return;
        var turn = GlobeTurn.Drag((from - _geometry.Center) / _geometry.Radius, (to - _geometry.Center) / _geometry.Radius);
        _rig.Orientation = GlobeTurn.Apply(_rig.Orientation, turn);
        _dragged += turn;
        _throwX.Add(_dragged.X, Now);
        _throwY.Add(_dragged.Y, Now);
        _draggedAt = Now;
    }

    /// <summary>Lets go: a throw coasts to rest, and unless a place is open the slow turn comes back later; call it on the render thread.</summary>
    public void Release()
    {
        if (!Held)
            return;
        Held = false;
        if (_reduced)
            return;
        var velocity = new Vector(_throwX.Velocity, _throwY.Velocity);
        var rest = RestBeforeSpin;
        if (Now - _draggedAt < StaleAfterMs && velocity != default)
            rest += Coast(velocity).Duration;
        if (_place is null)
            SpinAgain(rest);
    }

    private Animation Coast(Vector velocity)
    {
        var axis = velocity.Normalize();
        var speed = Math.Min(velocity.Length * 180 / Math.PI, MaxThrow);
        var turned = _rig.Coast = 0;
        return _coast = Presto.Animate(_rig, new()
        {
            ["Coast"] = new Inertia(speed) { TimeConstant = 500, RestDelta = .05 },
            OnUpdate = _ =>
            {
                _rig.Orientation = GlobeTurn.Apply(_rig.Orientation, axis * ((_rig.Coast - turned) * Math.PI / 180));
                turned = _rig.Coast;
            },
        });
    }

    private void SpinAgain(double delay) => _spin = Presto.Animate(_rig, new() { ["Spin"] = IdleSpin, Delay = delay, Duration = 1800, Ease = Eases.InOutSine });

    private void Halt()
    {
        _spin?.Cancel();
        _coast?.Cancel();
        _flight?.Cancel();
        (_rig.Spin, _rig.Flight) = (0, 1);
    }
    #endregion

    #region snippet GlobeFlight
    /// <summary>Turns to <paramref name="place"/> the shortest way from wherever the globe stands, and holds it there; call it on the render thread.</summary>
    public void FlyTo(City place)
    {
        Halt();
        Held = false;
        (_place, _reported) = (place, Unreported);
        var (from, to) = (_rig.Orientation, GlobeTurn.Facing(place.Latitude, place.Longitude));
        if (_reduced)
        {
            (_rig.Orientation, _rig.Zoom) = (to, PlaceZoom);
            return;
        }
        _rig.Flight = 0;
        _flight = Presto.Animate(_rig, new()
        {
            ["Flight"] = 1,
            ["Zoom"] = PlaceZoom,
            Duration = FlightTime,
            Ease = Eases.InOutCubic,
            // Slerp takes the shorter of the two ways around by itself.
            OnUpdate = _ => _rig.Orientation = Quaternion.Slerp(from, to, (float)_rig.Flight),
        });
    }

    /// <summary>Leaves the place flown to and goes back to the slow turn; call it on the render thread.</summary>
    public void Leave()
    {
        if (_place is null)
            return;
        _place = null;
        _flight?.Cancel();
        if (_reduced)
        {
            _rig.Zoom = 1;
            return;
        }
        Presto.Animate(_rig, new() { ["Zoom"] = 1, Duration = 900, Ease = Eases.InOutSine });
        if (!Held)
            SpinAgain(0);
    }
    #endregion

    /// <inheritdoc/>
    protected override void OnRender(ImmediateDrawingContext context, Size size)
    {
        PlaceGlobe(size);
        var (center, radius) = (_geometry.Center, _geometry.Radius);
        context.DrawEllipse(Halo(), null, center, radius * HaloReach, radius * HaloReach);
        context.DrawEllipse(DiscBrush, null, center, radius, radius);

        _dots.Clear();
        AddLand();
        AddGlints();
        if (_place is { } place)
            AddDot(place.Point, 2.5 * _dotSize * radius, Palette.Ink.Color, 1);
        FillDots(context, CollectionsMarshal.AsSpan(_dots));

        _points.Clear();
        _lines.Clear();
        _lineStart = 0;
        foreach (var pulse in _pulses)
            AddRing(pulse.Center.Point, pulse.Spread, PulseAngle, ShipmentColor);
        foreach (ref readonly var trip in _trips.AsSpan())
            AddRing(trip.To, (Now - trip.Start - trip.Flight) / RingLife, RingAngle, trip.Color);
        foreach (ref readonly var trip in _trips.AsSpan())
            AddArc(trip);
        StrokeLines(context, CollectionsMarshal.AsSpan(_points), CollectionsMarshal.AsSpan(_lines));
    }

    /// <summary>How much of a dot the opening's wave from the north pole has brought, by the dot's height on the globe, from 0 to 1.</summary>
    internal double Arrived(float y) => Math.Clamp(((_rig.Wave * (1 + WaveFront)) - ((1 - y) / 2)) / WaveFront, 0, 1);

    // Dots cover the same share of the land whatever their number.
    private static double DotSize(int count) => .3 * Math.Sqrt(4 * Math.PI / count);

    private void AddLand()
    {
        foreach (var dot in _land)
        {
            var arrived = Arrived(dot.Y);
            if (arrived <= 0)
                break;
            AddDot(dot, _dotSize * _geometry.Radius * arrived, Land, arrived);
        }
    }

    private void AddGlints()
    {
        foreach (ref readonly var glint in _glints.AsSpan())
        {
            var age = 1 - ((glint.End - Now) / GlintLife);
            if (age is >= 0 and < 1)
                AddDot(glint.At, 1.7 * _dotSize * _geometry.Radius * (1 - (.5 * age)), glint.Color, (1 - age) * Arrived(glint.At.Y));
        }
    }

    private void PlaceGlobe(Size size) =>
        _geometry.Update(_rig.Orientation, new Point(size.Width / 2, size.Height / 2), Math.Min(size.Width, size.Height) * DiscShare, _rig.Zoom);

    private void ReportPlace(City place)
    {
        var position = _geometry.Project(place.Point, out var depth);
        Point? shown = depth > 0 ? position : null;
        if (shown == _reported)
            return;
        _reported = shown;
        Report(place, shown);
    }

    // Apart from its callers, since a lambda's captures are allocated whether or not it is reached.
    private void Report(City place, Point? position) => PostToUI(() => PlaceMoved?.Invoke(place, position));

    private void Report(double fps) => PostToUI(() => FpsChanged?.Invoke(fps));

    // The far side is left out, and towards the limb a dot shrinks and dims as it turns away.
    private void AddDot(Vector3 at, double radius, Color color, double opacity)
    {
        var position = _geometry.Project(at, out var depth);
        if (depth > 0)
            _dots.Add(new(position, radius * (.45 + (.55 * depth)), color, opacity * (.12 + (.88 * depth))));
    }

    #region snippet GlobeArc
    private void AddArc(in Trip trip)
    {
        var head = (Now - trip.Start) / trip.Flight;
        if (head < 0 || head >= 1 + trip.Tail)
            return;
        for (var i = 0; i < ArcPoints; i++)
        {
            // From the tail's end to the head; both stop where the arc does, so the tail runs in after the head has landed.
            var share = i / (ArcPoints - 1d);
            var along = Math.Clamp(head - (trip.Tail * (1 - share)), 0, 1);
            LineTo(trip.Arc.At(trip.Eased ? Eases.InOutSine(along) : along), .6 + (2 * share), share * share, trip.Color, first: i == 0);
        }
        EndLine(trip.Color);
    }

    private void AddRing(Vector3 center, double age, double angle, Color color)
    {
        if (age is < 0 or >= 1)
            return;
        var (right, up) = Tangents(center);
        var (reach, height) = Math.SinCos(angle * Eases.OutQuad(age));
        for (var i = 0; i < RingPoints; i++)
        {
            var (sin, cos) = Math.SinCos(i * Math.Tau / (RingPoints - 1));
            LineTo((center * (float)height) + (right * (float)(cos * reach)) + (up * (float)(sin * reach)), 1.6, 1 - age, color, first: i == 0);
        }
        EndLine(color);
    }

    // Draws on to a point of the globe, leaving out what the globe hides.
    private void LineTo(Vector3 at, double width, double opacity, Color color, bool first)
    {
        var point = new ScenePoint(_geometry.Project(at, out var depth), width, opacity);
        var hidden = _geometry.Hidden(point.Position, depth);
        if (!first && hidden != _last.Hidden)
        {
            var from = _last.Point;
            var edge = hidden
                ? _geometry.Crossing(from.Position, _last.Depth, point.Position, depth)
                : 1 - _geometry.Crossing(point.Position, depth, from.Position, _last.Depth);
            _points.Add(new(from.Position + ((point.Position - from.Position) * edge), from.Width + ((width - from.Width) * edge), from.Opacity + ((opacity - from.Opacity) * edge)));
            if (hidden)
                EndLine(color);
        }
        if (!hidden)
            _points.Add(point);
        _last = (point, depth, hidden);
    }
    #endregion

    private void EndLine(Color color)
    {
        if (_points.Count > _lineStart)
            _lines.Add(new(_lineStart, _points.Count - _lineStart, color));
        _lineStart = _points.Count;
    }

    private void Step(Timer timer)
    {
        if (FpsMeter.TrySample(timer, ref _frames, ref _windowStart, out var fps))
            Report(fps);
        if (_rig.Spin != 0)
        {
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(_rig.Spin * timer.DeltaTime / 1000 * Math.PI / 180));
            _rig.Orientation = Quaternion.Normalize(_rig.Orientation * turn);
        }
        PlaceGlobe(Size);
        if (_place is { } place && _rig.Flight >= 1)
            ReportPlace(place);
        var frame = Now - _steppedAt;
        _steppedAt = Now;
        if (_isOpen && _quality.RanLong(frame))
            StepDown();
    }

    private void StepDown()
    {
        if (_land != _halfLand)
        {
            (_land, _dotSize) = (_halfLand, _halfDotSize);
            if (DotsHalved is { } halved)
                PostToUI(halved);
        }
        else if (!_halvedArcs)
        {
            _halvedArcs = true;
            if (ArcsHalved is { } halved)
                PostToUI(halved);
        }
    }

    // Scattered around the city, so that a rush there twinkles instead of holding one dot lit.
    private void AddGlint(in Order order, double start)
    {
        var city = order.To.Point;
        var (right, up) = Tangents(city);
        var (sin, cos) = Math.SinCos(order.Sequence * 2.4);
        var reach = GlintSpread * Math.Sqrt(order.Sequence * .755 % 1);
        var at = Vector3.Normalize(city + (right * (float)(cos * reach)) + (up * (float)(sin * reach)));
        _glints[_nextGlint] = new Glint(at, start + GlintLife, ColorOf(order.Kind));
        _nextGlint = (_nextGlint + 1) % MaxGlints;
    }

    // No city is near a pole, where these would have no direction.
    private static (Vector3 Right, Vector3 Up) Tangents(Vector3 at)
    {
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, at));
        return (right, Vector3.Cross(at, right));
    }

    private static Color ColorOf(OrderKind kind) => kind == OrderKind.Order ? OrderColor : ShipmentColor;

    private IImmutableBrush Halo()
    {
        var level = (int)Math.Round(_rig.Halo * Levels);
        var glow = Palette.Accent.Color;
        const double limb = 1 / HaloReach;
        return _haloBrushes[level] ??= new ImmutableRadialGradientBrush(
            [
                new(limb - .02, Color.FromArgb(95, glow.R, glow.G, glow.B)),
                new(limb + ((1 - limb) * .3), Color.FromArgb(32, glow.R, glow.G, glow.B)),
                new(1, Color.FromArgb(0, glow.R, glow.G, glow.B)),
            ],
            level / (double)Levels, radiusX: RelativeScalar.Middle, radiusY: RelativeScalar.Middle);
    }

    /// <summary>The globe as a whole: how it is turned, how fast it turns and how much of it has arrived.</summary>
    internal sealed class Rig
    {
        /// <summary>Starts over the Atlantic, seen from a little north of the equator.</summary>
        public Quaternion Orientation { get; set; } =
            Quaternion.CreateFromAxisAngle(Vector3.UnitX, .38f) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, .5f);

        public double Zoom { get; set; } = 1;

        /// <summary>The turn about the globe's own axis, in degrees a second.</summary>
        public double Spin { get; set; }

        /// <summary>How far a flight to a place has come, from 0 to 1.</summary>
        public double Flight { get; set; } = 1;

        /// <summary>How far a throw has carried the globe, in degrees about the throw's axis.</summary>
        public double Coast { get; set; }

        /// <summary>How far the dots have arrived from the north pole, from 0 to 1.</summary>
        public double Wave { get; set; }

        public double Halo { get; set; }
    }

    /// <summary>The ring around a fulfillment center as a parcel leaves: <see cref="Spread"/> runs from 0 to 1, where it is gone.</summary>
    internal sealed class Pulse(City center)
    {
        public City Center { get; } = center;

        public double Spread { get; set; } = 1;
    }

    private readonly struct Trip
    {
        public Trip(in Order order, double start)
        {
            var isOrder = Eased = order.Kind == OrderKind.Order;
            To = order.To.Point;
            Arc = new GlobeArc(order.From.Point, To, isOrder ? OrderHeight : ShipmentHeight);
            (Flight, Tail) = isOrder ? (OrderStream.OrderFlight, OrderTail) : (OrderStream.ShipmentFlight, ShipmentTail);
            Color = ColorOf(order.Kind);
            Start = start;
            End = start + Flight + Math.Max(RingLife, Flight * Tail);
        }

        public GlobeArc Arc { get; }

        public Vector3 To { get; }

        public Color Color { get; }

        public bool Eased { get; }

        public double Flight { get; }

        public double Tail { get; }

        public double Start { get; }

        public double End { get; }
    }

    private readonly record struct Glint(Vector3 At, double End, Color Color);
}
