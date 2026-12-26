using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto;

/// <summary>An exit a <see cref="HideBatch"/> plays.</summary>
internal interface IHideExit
{
    /// <summary>Starts the exit; <paramref name="ended"/> runs each time it comes to an end, in either direction, at once when it is instant.</summary>
    void Start(Action ended);

    /// <summary>Plays the exit back from where it stands, ending it at once when it is still inside its delay.</summary>
    void PlayBack();

    void PlayForward();

    /// <param name="hidden">Whether the host has hidden, rather than been shown again.</param>
    void Revert(bool hidden);
}

/// <summary>
/// The hide of a host whose <see cref="Presence.ExitOnHideProperty"/> is true: the exits of what it shows, one batch in
/// visual-tree order, and the host's own exit, if it has one, timed against them by a <see cref="MotionOrder"/>.
/// </summary>
/// <remarks>
/// With no <c>host</c> only <c>own</c> plays. <c>ended</c> runs when every exit has ended, whichever way they played. It has
/// to call <see cref="Release"/> once it has hidden the host, so no frame shows the content at rest.
/// </remarks>
internal sealed class HideBatch(Control? host, MotionOrder order, AnimationThread thread, IHideExit? own, Action ended) : IRevertible, IReleasable
{
    // Hosts hidden this turn, whose batch waits for the hosts around them that the same change hides.
    private static readonly List<Presence.Tracker> s_pending = [];

    // Read as the hide begins, since a view model can clear the flags before the batch starts.
    private readonly Control? _host = ReadOrigins(host);
    private readonly Scope? _scope = Engine.Current.CurrentScope;
    private readonly List<Presence.Tracker> _joined = [];
    private readonly List<Presence.Tracker> _unseen = [];
    private readonly List<Step> _content = [];
    private Step? _own;
    private bool _advancing;

    /// <summary>When the host's own exit starts, for what has not started yet.</summary>
    public MotionOrder Order { get; set; } = order;

    /// <summary>Whether the exits play back, as they do once the host is shown again.</summary>
    public bool Back { get; private set; }

    public bool IsReleased { get; private set; }

    void IRevertible.Revert() => ended();

    /// <summary>Whether anything <paramref name="host"/> shows has an exit to play.</summary>
    public static bool HasExits(Control host) => Shown(host).Any(tracker => tracker.IsDrawn && tracker.Exit is not null);

    public static void Enqueue(Presence.Tracker host) => s_pending.Add(host);

    public static bool Drop(Presence.Tracker host) => s_pending.Remove(host);

    public static void StartPending()
    {
        // The hold hid from a host's notifications that it was shown again in the same turn, which drops it here.
        foreach (var host in s_pending.ToArray())
            host.Sync();
        if (s_pending.Count == 0)
            return;
        var outermost = s_pending.Find(host => !s_pending.Exists(other => other.Control.IsVisualAncestorOf(host.Control)))!;
        s_pending.Remove(outermost);
        try
        {
            outermost.StartBatch();
        }
        finally
        {
            StartPending();
        }
    }

    public void Start()
    {
        var leaving = new List<(Presence.Tracker Tracker, AnimationBuilder Exit)>();
        foreach (var tracker in _host is null ? [] : Shown(_host).ToList())
        {
            tracker.Join(this);
            _joined.Add(tracker);
            if (!tracker.IsDrawn)
            {
                _unseen.Add(tracker);
                tracker.PauseArrival(true);
            }
            else if (tracker.Exit is { } exit)
            {
                leaving.Add((tracker, exit));
            }
        }
        var targets = leaving.ConvertAll(member => (object)member.Tracker.Control);
        var tracks = new TrackCache();
        for (var i = 0; i < leaving.Count; i++)
        {
            var (index, (tracker, exit)) = (i, leaving[i]);
            _content.Add(new Step(this, tracker, end => tracker.StartExit(exit, thread, index, targets, tracks, end)));
        }
        if (own is not null)
            _own = new Step(this, own, own.Start);
        Advance();
        // After the exits it starts with, so a scope's revert reaches it first; those ending one by one would start the next.
        if (!IsReleased)
            _scope?.Register(this);
    }

    public void PlayBack()
    {
        if (!Back)
            Turn(back: true);
    }

    public void PlayForward() => Turn(back: false);

    /// <summary>Ends the exits whose animation is gone, as a scope's revert leaves those of split text.</summary>
    public void Poll()
    {
        for (var i = 0; i < _joined.Count; i++)
            _joined[i].EndIfGone();
    }

    /// <summary>Takes out <paramref name="tracker"/>, whose element left the tree or lost its builders.</summary>
    public void Leave(Presence.Tracker tracker)
    {
        _joined.Remove(tracker);
        _unseen.Remove(tracker);
        if (_content.Find(step => step.Exit == tracker) is { } step)
        {
            _content.Remove(step);
            step.Revert();
        }
        tracker.Part();
        // A surface that has closed takes its content out one by one, which is not the content ending.
        if (_host!.IsAttachedToVisualTree())
            Advance();
    }

    /// <summary>Reverts every exit and lets go of the elements.</summary>
    public void Release()
    {
        IsReleased = true;
        _own?.Revert();
        foreach (var step in _content)
            step.Revert();
        if (!Back)
        {
            foreach (var tracker in _unseen)
                tracker.RevertArrival();
        }

        foreach (var tracker in _joined)
            tracker.Part();
    }

    private void Turn(bool back)
    {
        Back = back;
        foreach (var tracker in _joined)
            tracker.HoldLeaving(!back);
        foreach (var tracker in _unseen)
            tracker.PauseArrival(!back);
        // An exit can end inside the call that turns it, and reverted there it would play on.
        _advancing = true;
        _own?.Turn();
        foreach (var step in _content)
            step.Turn();
        _advancing = false;
        Advance();
    }

    private void Advance()
    {
        if (_advancing || IsReleased)
            return;
        _advancing = true;
        var engine = Engine.Current;
        var scope = engine.CurrentScope;
        engine.CurrentScope = _scope;
        try
        {
            if (!Back)
            {
                var ownFirst = Order == MotionOrder.BeforeChildren && _own is not null;
                if (!ownFirst)
                    StartContent();
                if (Order != MotionOrder.AfterChildren || _content.TrueForAll(step => step.State == StepState.Ended))
                    _own?.Start();
                if (ownFirst && _own!.State == StepState.Ended)
                    StartContent();
            }
        }
        catch
        {
            ended();
            throw;
        }
        finally
        {
            engine.CurrentScope = scope;
            _advancing = false;
        }
        if (_own?.State != StepState.Playing && !_content.Exists(step => step.State == StepState.Playing))
            ended();
    }

    private void StartContent()
    {
        for (var i = 0; i < _content.Count; i++)
            _content[i].Start();
    }

    private static Control? ReadOrigins(Control? host)
    {
        if (host is not null)
        {
            foreach (var tracker in Shown(host))
                tracker.ReadOrigin();
        }

        return host;
    }

    private static IEnumerable<Presence.Tracker> Shown(Visual parent)
    {
        foreach (var child in parent.GetVisualChildren())
        {
            var tracker = Presence.TrackerOf(child);
            // A host hidden in the same pass is still held, and leaves with this batch.
            var pending = tracker is not null && s_pending.Contains(tracker);
            if (!child.IsVisible || (!pending && !Presence.BaseVisible(child)))
                continue;
            if (pending || tracker is { IsLeaving: false })
                yield return tracker!;
            // What is under a transparent element does not show either.
            if (CompositorScratch.Seed(child).Opacity == 0)
                continue;
            foreach (var below in Shown(child))
                yield return below;
        }
    }

    private enum StepState
    {
        Waiting,
        Playing,
        Ended,
    }

    private sealed class Step(HideBatch batch, IHideExit exit, Action<Action> start)
    {
        public IHideExit Exit => exit;

        public StepState State { get; private set; }

        public void Start()
        {
            if (State != StepState.Waiting)
                return;
            State = StepState.Playing;
            start(End);
        }

        public void Turn()
        {
            if (State == StepState.Waiting)
                return;
            State = StepState.Playing;
            if (batch.Back)
                exit.PlayBack();
            else
                exit.PlayForward();
        }

        public void Revert()
        {
            if (State == StepState.Waiting)
                return;
            State = StepState.Waiting;
            exit.Revert(!batch.Back);
        }

        private void End()
        {
            if (State != StepState.Playing)
                return;
            // Wound back, it can start anew when the host is hidden again.
            if (batch.Back)
                Revert();
            else
                State = StepState.Ended;
            batch.Advance();
        }
    }
}
