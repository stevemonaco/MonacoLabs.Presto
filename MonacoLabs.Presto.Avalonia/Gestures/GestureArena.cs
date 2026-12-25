using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Draggables;

namespace MonacoLabs.Presto.Gestures;

/// <summary>
/// Decides which gesture gets one pressed pointer, as Flutter's gesture arena does: members join on the press with a
/// <see cref="GestureGate"/>, the first gate to pass wins (the deepest element on a tie), and every other member is told it lost.
/// </summary>
internal sealed class GestureArena
{
    private static readonly Dictionary<IPointer, GestureArena> s_open = [];
    private static readonly Dictionary<IPointer, TopLevel> s_grabbed = [];
    // Ends a grab whose gesture never let go, so the pointer's next press can open an arena.
    private static readonly EventHandler<PointerReleasedEventArgs> s_letGoOnRelease = (_, e) => LetGo(e.Pointer);

    private readonly IPointer _pointer;
    private readonly TopLevel _root;
    private readonly Point _pressedAt;
    private readonly double _openedAt;
    private readonly bool _touch;
    private readonly InputElement? _watched;
    private readonly List<Entry> _members = [];
    private Point _pointerAt;
    private Timer? _hold;
    private Entry? _holding;

    private GestureArena(PointerPressedEventArgs e, TopLevel root)
    {
        _pointer = e.Pointer;
        _root = root;
        _pressedAt = _pointerAt = e.GetPosition(null);
        _openedAt = Presto.Engine.Now;
        _touch = e.Pointer.Type != PointerType.Mouse;
        root.AddHandler(InputElement.PointerMovedEvent, HandleMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        root.AddHandler(InputElement.PointerReleasedEvent, HandleReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
        // The pointer is implicitly captured to the pressed element, and any capture taken from it raises PointerCaptureLost there.
        _watched = (e.Pointer.Captured ?? e.Source) as InputElement;
        if (_watched is not null)
            _watched.PointerCaptureLost += HandleCaptureLost;
    }

    /// <summary>Adds <paramref name="member"/> to the pointer's arena, opening one, unless a gesture outside the arena grabbed the pointer.</summary>
    /// <returns>Whether the member joined; a refused member arms nothing.</returns>
    public static bool Join(PointerPressedEventArgs e, IGestureMember member, GestureGate gate)
    {
        if (s_grabbed.ContainsKey(e.Pointer))
            return false;
        if (!s_open.TryGetValue(e.Pointer, out var arena))
        {
            var root = TopLevel.GetTopLevel(member.Element)!;
            s_open[e.Pointer] = arena = new GestureArena(e, root);
        }
        arena._members.Add(new Entry(member, gate) { Holding = arena._touch && gate.Hold > 0 });
        arena.ArmHold();
        return true;
    }

    /// <summary>
    /// Records <paramref name="pointer"/> as grabbed by a gesture outside the arena, on <paramref name="element"/>'s press: an open
    /// arena closes, telling its members they lost, and later joins are refused until <see cref="LetGo"/> or the pointer's release.
    /// </summary>
    public static void Grabbed(IPointer pointer, Visual element)
    {
        if (s_open.TryGetValue(pointer, out var arena))
            arena.Abandon();
        if (TopLevel.GetTopLevel(element) is not { } root || !s_grabbed.TryAdd(pointer, root))
            return;
        root.AddHandler(InputElement.PointerReleasedEvent, s_letGoOnRelease, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    public static void LetGo(IPointer pointer)
    {
        if (s_grabbed.Remove(pointer, out var root))
            root.RemoveHandler(InputElement.PointerReleasedEvent, s_letGoOnRelease);
    }

    /// <summary>Takes <paramref name="member"/> out of the pointer's arena without telling it anything, if the arena is still open.</summary>
    public static void Leave(IPointer pointer, IGestureMember member)
    {
        if (!s_open.TryGetValue(pointer, out var arena))
            return;
        arena._members.RemoveAll(entry => entry.Member == member);
        arena.Rearm();
    }

    /// <summary>Whether a draggable waits for the pointer, which belongs to it or to a scroller, so a gesture around it leaves the press alone.</summary>
    public static bool HasDraggable(IPointer pointer) => s_open.TryGetValue(pointer, out var arena) && arena._members.Exists(entry => entry.Member is Draggable);

    private static int Depth(Visual visual)
    {
        var depth = 0;
        for (var parent = visual.GetVisualParent(); parent is not null; parent = parent.GetVisualParent())
            depth++;
        return depth;
    }

    private void HandleMoved(object? sender, PointerEventArgs e)
    {
        if (e.Pointer != _pointer)
            return;
        _pointerAt = e.GetPosition(null);
        Vector travel = _pointerAt - _pressedAt;
        Entry? winner = null;
        var deepest = -1;
        foreach (var entry in _members)
        {
            entry.Verdict = entry.Gate.Judge(travel, _touch);
            if (entry.Verdict != true)
                continue;
            var depth = Depth(entry.Member.Element);
            if (depth > deepest)
                (winner, deepest) = (entry, depth);
        }
        if (winner is not null)
        {
            Win(winner, held: false);
            e.PreventGestureRecognition();
            return;
        }
        for (var i = _members.Count - 1; i >= 0; i--)
        {
            var entry = _members[i];
            if (entry.Holding && travel.Length > GestureGate.TouchSlop)
                entry.Holding = false;
            if (entry.Verdict != false)
                continue;
            _members.RemoveAt(i);
            entry.Member.Lost();
        }
        Rearm();
    }

    private void HandleReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer != _pointer)
            return;
        Close();
        foreach (var entry in _members)
            entry.Member.EndedWithoutClaim();
    }

    private void HandleCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (e.Pointer == _pointer)
            Abandon();
    }

    private void Abandon()
    {
        Close();
        foreach (var entry in _members)
            entry.Member.Lost();
    }

    // Closed first, so the capture made for the winner is not taken for an outside one.
    private void Win(Entry winner, bool held)
    {
        Close();
        _pointer.Capture(winner.Member.CaptureTarget);
        winner.Member.Won(_pointerAt, held);
        foreach (var entry in _members)
        {
            if (entry != winner)
                entry.Member.Lost();
        }
    }

    private void Rearm()
    {
        if (_members.Count == 0)
            Close();
        else
            ArmHold();
    }

    private void ArmHold()
    {
        Entry? next = null;
        foreach (var entry in _members)
        {
            if (entry.Holding && (next is null || entry.Gate.Hold < next.Gate.Hold))
                next = entry;
        }
        if (next == _holding)
            return;
        _hold?.Cancel();
        _hold = null;
        _holding = next;
        if (next is null)
            return;
        using var origin = PrestoDiagnostics.Origin("Gestures");
        _hold = Presto.CreateTimer(new TimerParams
        {
            Duration = Math.Max(0, next.Gate.Hold - (Presto.Engine.Now - _openedAt)),
            OnComplete = _ => Win(_holding!, held: true),
        });
    }

    private void Close()
    {
        s_open.Remove(_pointer);
        _root.RemoveHandler(InputElement.PointerMovedEvent, HandleMoved);
        _root.RemoveHandler(InputElement.PointerReleasedEvent, HandleReleased);
        if (_watched is not null)
            _watched.PointerCaptureLost -= HandleCaptureLost;
        _hold?.Cancel();
        _hold = null;
        _holding = null;
    }

    private sealed class Entry(IGestureMember member, GestureGate gate)
    {
        public IGestureMember Member { get; } = member;

        public GestureGate Gate { get; } = gate;

        public bool Holding { get; set; }

        public bool? Verdict { get; set; }
    }
}
