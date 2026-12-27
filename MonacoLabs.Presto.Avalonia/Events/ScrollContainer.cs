using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Diagnostics;

namespace MonacoLabs.Presto.Events;

/// <summary>
/// The scroll state one <see cref="ScrollViewer"/>'s observers share —
/// offset, velocity and direction — sampled by tickers that only run while the scroller is moving and an observer watches it.
/// </summary>
/// <remarks>
/// One container exists per scroller for as long as an observer, a <see cref="PrestoAvalonia.ScrollValue"/>, a
/// <see cref="PrestoAvalonia.ScrollRemainingValue"/>, a <see cref="Scroll.SpeedProperty"/> element, a <see cref="Parallax.SceneProperty"/>
/// host, a <see cref="Scroll.CueForProperty"/> element or a <see cref="Scroll.FadeEdgesProperty"/> control watches it, and reverts with the last of them.
/// The data timer is paused with the scroll ticker when the wake window closes — a deliberate divergence from anime.js,
/// where it runs on forever — so the engine runs out of children and can sleep while an idle observer is alive.
/// </remarks>
public sealed class ScrollContainer
{
    private const double DataFrameRate = 30;
    private const double ResizeDuration = 250;
    private const double WakeDuration = 500;
    private const RoutingStrategies PointerRoutes = RoutingStrategies.Tunnel | RoutingStrategies.Bubble;

    internal static readonly ConditionalWeakTable<ScrollViewer, ScrollContainer> Containers = new();

    private readonly List<ScrollObserver> _observers = [];
    private readonly List<(MotionValue Value, bool Horizontal, ScrollMeasure Measure)> _values = [];
    private readonly List<Scroll.SpeedLayer> _speedLayers = [];
    private readonly List<Parallax.Host> _scenes = [];
    private readonly List<ScrollCue> _cues = [];
    private readonly HashSet<IPointer> _pressedPointers = [];
    private readonly Dictionary<int, Interactive> _heldGestures = [];
    private readonly Timer _scrollTicker;
    private readonly Timer _dataTimer;
    private TopLevel? _pointerRoot;
    private double _prevScrollX;
    private double _prevScrollY;

    private ScrollContainer(ScrollViewer scroller)
    {
        Scroller = scroller;
        using var origin = PrestoDiagnostics.Origin("ScrollObserver");
        // Every user of the scroller shares them, so the first one's scope and defaults must not reach them.
        var engine = Engine.Current;
        var scope = engine.CurrentScope;
        var defaults = engine.Defaults;
        engine.CurrentScope = null;
        engine.Defaults = new PrestoDefaults();
        try
        {
            _dataTimer = Presto.CreateTimer(new TimerParams
            {
                Autoplay = false,
                FrameRate = DataFrameRate,
                OnUpdate = UpdateScrollData,
            });
            _scrollTicker = Presto.CreateTimer(new TimerParams
            {
                Autoplay = false,
                OnUpdate = _ => ForEach(_observers, static observer => observer.HandleScroll(), BackwardX || BackwardY),
            });
            ResizeTicker = Presto.CreateTimer(new TimerParams
            {
                Autoplay = false,
                Duration = ResizeDuration * Globals.TimeScale,
                OnComplete = _ => Refresh(),
            });
            WakeTicker = Presto.CreateTimer(new TimerParams
            {
                Autoplay = false,
                Duration = WakeDuration * Globals.TimeScale,
                OnBegin = _ =>
                {
                    _scrollTicker.Resume();
                    _dataTimer.Resume();
                },
                OnComplete = _ =>
                {
                    _scrollTicker.Pause();
                    _dataTimer.Pause();
                },
            });
        }
        finally
        {
            engine.CurrentScope = scope;
            engine.Defaults = defaults;
        }

        UpdateScrollCoords();
        scroller.PropertyChanged += HandlePropertyChanged;
        scroller.AddHandler(InputElement.PointerPressedEvent, HandlePointerPressed, PointerRoutes, handledEventsToo: true);
        scroller.AddHandler(InputElement.PointerReleasedEvent, HandlePointerReleased, PointerRoutes, handledEventsToo: true);
        scroller.AddHandler(InputElement.PointerCaptureLostEvent, HandlePointerCaptureLost, RoutingStrategies.Direct, handledEventsToo: true);
        scroller.AddHandler(InputElement.ScrollGestureEvent, HandleScrollGesture, handledEventsToo: true);
    }

    /// <summary>The scroller this state is sampled from.</summary>
    public ScrollViewer Scroller { get; }

    /// <summary>The scroller's offset on that axis, rounded to whole pixels.</summary>
    public double ScrollX { get; private set; }

    /// <inheritdoc cref="ScrollX"/>
    public double ScrollY { get; private set; }

    /// <summary>Scroll speed in pixels per millisecond, sampled at 30 fps.</summary>
    public double Velocity { get; private set; }

    /// <summary>Whether the last movement on that axis was towards the start of the content.</summary>
    public bool BackwardX { get; private set; }

    /// <inheritdoc cref="BackwardX"/>
    public bool BackwardY { get; private set; }

    /// <summary>Whether a pointer is pressed on the scroller, its scrollbars included, until it lifts, even when a touch or pen scroll takes it over.</summary>
    internal bool PointerDown => _pressedPointers.Count > 0 || _heldGestures.Count > 0;

    /// <summary>Debounces the observer refresh after the scroller's viewport or content size changes.</summary>
    internal Timer ResizeTicker { get; }

    /// <summary>Keeps the observer ticker and the data timer running for half a second after the last scroll.</summary>
    internal Timer WakeTicker { get; }

    /// <summary>Measures every observer's bounds again and re-reads the scroll position against them.</summary>
    public ScrollContainer Refresh()
    {
        RefreshObservers();
        HandleScroll();
        return this;
    }

    internal static ScrollContainer Register(ScrollViewer scroller, ScrollObserver observer)
    {
        var container = Get(scroller);
        container._observers.Add(observer);
        if (container._observers.Count == 1)
            container.WakeForFirstObserver();
        return container;
    }

    internal static ScrollContainer Register(ScrollViewer scroller, Scroll.SpeedLayer layer)
    {
        var container = Get(scroller);
        container._speedLayers.Add(layer);
        return container;
    }

    internal static ScrollContainer Register(ScrollViewer scroller, Parallax.Host scene)
    {
        var container = Get(scroller);
        container._scenes.Add(scene);
        return container;
    }

    internal static ScrollContainer Register(ScrollViewer scroller, ScrollCue cue)
    {
        var container = Get(scroller);
        container._cues.Add(cue);
        return container;
    }

    internal enum ScrollMeasure { Offset, Progress, Remaining }

    internal static MotionValue AddValue(ScrollViewer scroller, ScrollAxis axis, ScrollMeasure measure)
    {
        var container = Get(scroller);
        var horizontal = axis == ScrollAxis.Horizontal;
        var value = new MotionValue(Engine.Current, [], container.Read(horizontal, measure));
        container._values.Add((value, horizontal, measure));
        return value;
    }

    internal void Remove(ScrollObserver observer)
    {
        _observers.Remove(observer);
        RevertIfUnused();
    }

    internal void Remove(Scroll.SpeedLayer layer)
    {
        _speedLayers.Remove(layer);
        RevertIfUnused();
    }

    internal void Remove(Parallax.Host scene)
    {
        _scenes.Remove(scene);
        RevertIfUnused();
    }

    internal void Remove(ScrollCue cue)
    {
        _cues.Remove(cue);
        RevertIfUnused();
    }

    internal void RemoveValue(MotionValue value)
    {
        var index = _values.FindIndex(entry => entry.Value == value);
        if (index >= 0)
            _values.RemoveAt(index);
        RevertIfUnused();
    }

    private static ScrollContainer Get(ScrollViewer scroller) => Containers.GetValue(scroller, static scroller => new ScrollContainer(scroller));

    private void RevertIfUnused()
    {
        if (_observers.Count > 0 || _values.Count > 0 || _speedLayers.Count > 0 || _scenes.Count > 0 || _cues.Count > 0)
            return;
        Scroller.PropertyChanged -= HandlePropertyChanged;
        Scroller.RemoveHandler(InputElement.PointerPressedEvent, HandlePointerPressed);
        Scroller.RemoveHandler(InputElement.PointerReleasedEvent, HandlePointerReleased);
        Scroller.RemoveHandler(InputElement.PointerCaptureLostEvent, HandlePointerCaptureLost);
        Scroller.RemoveHandler(InputElement.ScrollGestureEvent, HandleScrollGesture);
        UnwatchPointerRoot();
        _pressedPointers.Clear();
        foreach (var target in _heldGestures.Values)
            UnwatchGesture(target);
        _heldGestures.Clear();
        _scrollTicker.Cancel();
        _dataTimer.Cancel();
        ResizeTicker.Cancel();
        WakeTicker.Cancel();
        Containers.Remove(Scroller);
    }

    internal void RefreshObservers() => ForEach(_observers, static observer =>
    {
        if (!observer.Ready)
            return;
        observer.Refresh();
        observer.RaiseResize();
    });

    internal void HandleScroll()
    {
        UpdateScrollCoords();
        if (_observers.Count > 0)
            WakeTicker.Restart();
    }

    // Nothing sampled the offset while no observer watched, so the first sample must not read the whole gap as one movement.
    private void WakeForFirstObserver()
    {
        _prevScrollX = ScrollX;
        _prevScrollY = ScrollY;
        WakeTicker.Restart();
    }

    private static void ForEach<T>(List<T> items, Action<T> action, bool reverse = false) where T : class
    {
        // An item can remove itself from inside the action, so the index is re-read instead of cached.
        for (var i = reverse ? items.Count - 1 : 0; i >= 0 && i < items.Count;)
        {
            var item = items[i];
            action(item);
            if (reverse)
                i--;
            else if (i < items.Count && ReferenceEquals(items[i], item))
                i++;
        }
    }

    private void HandlePropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ScrollViewer.OffsetProperty)
        {
            HandleScroll();
            // Pins, parallax and cues move in this notification rather than on the next tick, so they never trail the scroll by a frame.
            ForEach(_observers, static observer => observer.HandleOffsetChanged());
            ForEach(_speedLayers, static layer => layer.Update());
            ForEach(_scenes, static scene => scene.Update());
            UpdateCues();
        }
        else if (e.Property == ScrollViewer.ViewportProperty || e.Property == ScrollViewer.ExtentProperty)
        {
            ResizeTicker.Restart();
            UpdateValues();
            // Unlike observers, parallax elements are visible before the debounced refresh, so they measure the viewport they get now.
            ForEach(_speedLayers, static layer => layer.Measure());
            UpdateCues();
        }
    }

    internal void UpdateCues() => ForEach(_cues, static cue => cue.Update());

    private void HandlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!_pressedPointers.Add(e.Pointer))
            return;
        if (_pressedPointers.Count == 1)
            WatchPointerRoot();
    }

    private void HandlePointerReleased(object? sender, PointerReleasedEventArgs e) => ReleasePointer(e.Pointer);

    private void HandlePointerCaptureLost(object? sender, PointerCaptureLostEventArgs e) => ReleasePointer(e.Pointer);

    private void ReleasePointer(IPointer pointer)
    {
        if (_pressedPointers.Remove(pointer))
            WaitOnceReleased();
    }

    private void HandleScrollGesture(object? sender, ScrollGestureEventArgs e)
    {
        // Inertia raises the event too, once the finger has lifted.
        if (_pressedPointers.Count == 0 || e.Source is not Interactive target || !_heldGestures.TryAdd(e.Id, target))
            return;
        // Not on the scroller: a nested scroller that leaves the tree mid-scroll ends its gesture where nothing bubbles here.
        target.AddHandler(InputElement.ScrollGestureInertiaStartingEvent, HandleScrollInertiaStarting, handledEventsToo: true);
        target.AddHandler(InputElement.ScrollGestureEndedEvent, HandleScrollGestureEnded, handledEventsToo: true);
    }

    private void HandleScrollInertiaStarting(object? sender, ScrollGestureInertiaStartingEventArgs e) => ReleaseGesture(e.Id);

    private void HandleScrollGestureEnded(object? sender, ScrollGestureEndedEventArgs e) => ReleaseGesture(e.Id);

    private void ReleaseGesture(int id)
    {
        if (!_heldGestures.Remove(id, out var target))
            return;
        UnwatchGesture(target);
        WaitOnceReleased();
    }

    private void UnwatchGesture(Interactive target)
    {
        target.RemoveHandler(InputElement.ScrollGestureInertiaStartingEvent, HandleScrollInertiaStarting);
        target.RemoveHandler(InputElement.ScrollGestureEndedEvent, HandleScrollGestureEnded);
    }

    private void WaitOnceReleased()
    {
        if (PointerDown)
            return;
        UnwatchPointerRoot();
        WaitToSnap();
    }

    private void WatchPointerRoot()
    {
        if (_pointerRoot != null || TopLevel.GetTopLevel(Scroller) is not { } root)
            return;
        _pointerRoot = root;
        root.AddHandler(InputElement.PointerReleasedEvent, HandlePointerReleased, PointerRoutes, handledEventsToo: true);
    }

    private void UnwatchPointerRoot()
    {
        if (_pointerRoot is not { } root)
            return;
        _pointerRoot = null;
        root.RemoveHandler(InputElement.PointerReleasedEvent, HandlePointerReleased);
    }

    internal void WaitToSnap() => ForEach(_observers, static observer => observer.WaitToSnap());

    private void UpdateScrollCoords()
    {
        var offset = Scroller.Offset;
        ScrollX = Utils.Round(offset.X, 0);
        ScrollY = Utils.Round(offset.Y, 0);
        UpdateValues();
    }

    private void UpdateValues()
    {
        for (var i = 0; i < _values.Count;)
        {
            var (value, horizontal, measure) = _values[i];
            value.Assign(Read(horizontal, measure));
            if (i < _values.Count && ReferenceEquals(_values[i].Value, value))
                i++;
        }
    }

    internal double Read(bool horizontal, ScrollMeasure measure)
    {
        var scroll = horizontal ? ScrollX : ScrollY;
        if (measure == ScrollMeasure.Offset)
            return scroll;
        var range = horizontal ? Scroller.Extent.Width - Scroller.Viewport.Width : Scroller.Extent.Height - Scroller.Viewport.Height;
        if (measure == ScrollMeasure.Remaining)
            return Math.Max(0, Utils.Round(range - scroll, 0));
        return range > 0 ? Utils.Clamp(scroll / range, 0, 1) : 0;
    }

    private void UpdateScrollData(Timer self)
    {
        var deltaTime = self.DeltaTime;
        var px = _prevScrollX;
        var py = _prevScrollY;
        var nx = ScrollX;
        var ny = ScrollY;
        var dx = px - nx;
        var dy = py - ny;
        _prevScrollX = nx;
        _prevScrollY = ny;
        if (dx != 0)
            BackwardX = px > nx;
        if (dy != 0)
            BackwardY = py > ny;
        Velocity = Utils.Round(deltaTime > 0 ? Math.Sqrt(dx * dx + dy * dy) / deltaTime : 0, 5);
    }
}
