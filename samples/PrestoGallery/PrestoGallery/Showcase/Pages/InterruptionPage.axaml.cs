using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using MonacoLabs.Presto;
using static MonacoLabs.Presto.PrestoKeys;
using Timer = MonacoLabs.Presto.Timer;

namespace PrestoGallery.Showcase.Pages;

public partial class InterruptionPage : ShowcasePage
{
    private const double RetargetDuration = 900;
    private const double BurstSpacing = 160;
    private const int BurstTargets = 5;
    private const int BurstSeed = 7;
    private const int TrailLength = 40;
    private const double TrailInterval = 15;
    private const double TrailSpan = 600;
    private const double TrailOpacity = 0.6;
    private const double TrailDot = 6;
    private const double Ring = 16;
    private const double Ghost = 32;
    private const double GhostOpacity = 0.3;
    private const double HoverDuration = 500;
    private const double HoverLift = -14;
    private const double HoverScale = 1.12;

    private static readonly Composition[] Modes = [Composition.Replace, Composition.Overlap, Composition.Additive];

    private readonly Canvas[] _panes;
    private readonly Border[] _pucks;
    private readonly Ellipse[][] _trails;
    private readonly double[] _sampledAt = new double[TrailLength];
    private readonly List<Move>[] _moves = [[], [], []];
    private readonly Stack<Ellipse>[] _ringPool = [new(), new(), new()];
    private readonly Stack<Ellipse>[] _ghostPool = [new(), new(), new()];

    private int _trailHead;
    private double _lastSample;
    private Timeline? _burst;
    private Timer? _tracker;

    public InterruptionPage()
    {
        InitializeComponent();
        HowCode.Code = $"{Snippets.InterruptionRetarget}\n\n{Snippets.InterruptionCancelNewest}\n\n{Snippets.InterruptionHover}";
        _panes = [ReplacePane, OverlapPane, AdditivePane];
        _pucks = [ReplacePuck, OverlapPuck, AdditivePuck];
        _trails = new Ellipse[Modes.Length][];
        for (var i = 0; i < Modes.Length; i++)
        {
            _trails[i] = new Ellipse[TrailLength];
            for (var k = 0; k < TrailLength; k++)
            {
                var dot = new Ellipse
                {
                    Classes = { "trail" },
                    Width = TrailDot,
                    Height = TrailDot,
                    Fill = _pucks[i].Background,
                    Opacity = 0,
                    IsHitTestVisible = false,
                };
                _trails[i][k] = dot;
                _panes[i].Children.Insert(0, dot);
            }
        }
    }

    /// <summary>How many animations are still running on <paramref name="mode"/>'s puck.</summary>
    public int Alive(Composition mode) => Presto.GetAnimations(_pucks[Array.IndexOf(Modes, mode)]).Count;

    /// <summary>Retargets all three pucks five times, 160 ms apart, along the same seeded script every time.</summary>
    public void Burst()
    {
        var random = Utils.CreateSeededRandom(BurstSeed);
        _burst = Presto.CreateTimeline();
        for (var k = 0; k < BurstTargets; k++)
        {
            var target = new Point(random(0.1, 0.9, 2), random(0.1, 0.9, 2));
            _burst.Call(_ => Retarget(target), k * BurstSpacing);
        }
    }

    /// <summary>Cancels each pane's most recent animation that is still running.</summary>
    public void CancelNewest()
    {
        #region snippet InterruptionCancelNewest
        foreach (var puck in _pucks)
        {
            if (Presto.GetAnimations(puck) is [.., var newest])
                newest.Cancel();
        }
        #endregion
    }

    /// <summary>Where <paramref name="mode"/>'s puck center is drawn in its pane: its canvas slot plus the tweened translation.</summary>
    public Point Drawn(Composition mode)
    {
        var puck = _pucks[Array.IndexOf(Modes, mode)];
        return new Point(
            Canvas.GetLeft(puck) + (double)Presto.Get(puck, X)! + (puck.Width / 2),
            Canvas.GetTop(puck) + (double)Presto.Get(puck, Y)! + (puck.Height / 2));
    }

    protected override void OnAttached()
    {
        ClearTrails();
        for (var i = 0; i < Modes.Length; i++)
            ReleaseMoves(i);
        _tracker = Presto.CreateTimer(new TimerParams { OnUpdate = timer => Refresh(timer.CurrentTime) });
    }

    private void Refresh(double now)
    {
        var moving = _moves.Any(moves => moves.Count > 0);
        if (moving && now - _lastSample >= TrailInterval)
        {
            _lastSample = now;
            _trailHead = (_trailHead + 1) % TrailLength;
            _sampledAt[_trailHead] = now;
            for (var i = 0; i < Modes.Length; i++)
                Place(_trails[i][_trailHead], Drawn(Modes[i]), TrailDot);
        }
        for (var i = 0; i < Modes.Length; i++)
        {
            var trail = _trails[i];
            for (var k = 0; k < TrailLength; k++)
            {
                trail[k].Opacity = TrailOpacity * Math.Clamp(1 - ((now - _sampledAt[k]) / TrailSpan), 0, 1);
            }
            Track(i);
        }
        // At rest with the trails faded nothing is left to draw, so the page stops asking for frames until the next move.
        if (!moving && now - _lastSample >= TrailSpan)
            _tracker?.Pause();
    }

    // Each live move rings its target; in Overlap a ghost also shows where that move is still writing.
    private void Track(int pane)
    {
        var moves = _moves[pane];
        for (var k = moves.Count - 1; k >= 0; k--)
        {
            var move = moves[k];
            if (move.Animation.Completed || move.Animation.Canceled)
            {
                Release(pane, move);
                moves.RemoveAt(k);
                continue;
            }
            var progress = move.Animation.Progress;
            move.Ring.Opacity = 1 - (0.6 * progress);
            if (move.Ghost != null)
            {
                // The newest move is the one the puck shows, so only the moves it overwrites get a visible ghost.
                move.Ghost.Opacity = k == moves.Count - 1 ? 0 : GhostOpacity;
                var eased = Eases.OutQuad(progress);
                Place(move.Ghost, new Point(
                    move.From.X + ((move.To.X - move.From.X) * eased),
                    move.From.Y + ((move.To.Y - move.From.Y) * eased)), Ghost);
            }
        }
    }

    private static void Place(Ellipse ellipse, Point center, double size)
    {
        Canvas.SetLeft(ellipse, center.X - (size / 2));
        Canvas.SetTop(ellipse, center.Y - (size / 2));
    }

    private void Retarget(Point relative)
    {
        for (var i = 0; i < Modes.Length; i++)
        {
            var pane = _panes[i];
            var puck = _pucks[i];
            var mode = Modes[i];
            var from = Drawn(mode);
            #region snippet InterruptionRetarget
            var move = Scope.Execute(_ => puck.Animate(b => b
                .X((relative.X * pane.Bounds.Width) - Canvas.GetLeft(puck) - (puck.Width / 2))
                .Y((relative.Y * pane.Bounds.Height) - Canvas.GetTop(puck) - (puck.Height / 2))
                .Duration(RetargetDuration)
                .Ease(Eases.OutQuad)
                .Composition(mode)));
            #endregion
            var target = new Point(relative.X * pane.Bounds.Width, relative.Y * pane.Bounds.Height);
            var ring = Rent(i, ring: true);
            Place(ring, target, Ring);
            var ghost = mode == Composition.Overlap ? Rent(i, ring: false) : null;
            if (ghost != null)
                Place(ghost, from, Ghost);
            _moves[i].Add(new Move(move, from, target, ring, ghost));
        }
        _tracker?.Resume();
    }

    private Ellipse Rent(int pane, bool ring)
    {
        if ((ring ? _ringPool : _ghostPool)[pane].TryPop(out var pooled))
        {
            pooled.Opacity = ring ? 1 : 0;
            pooled.IsVisible = true;
            return pooled;
        }
        var brush = _pucks[pane].Background;
        var ellipse = ring
            ? new Ellipse { Classes = { "ring" }, Width = Ring, Height = Ring, Stroke = brush, StrokeThickness = 1.5, IsHitTestVisible = false }
            : new Ellipse { Classes = { "ghost" }, Width = Ghost, Height = Ghost, Fill = brush, Opacity = 0, IsHitTestVisible = false };
        _panes[pane].Children.Insert(_panes[pane].Children.IndexOf(_pucks[pane]), ellipse);
        return ellipse;
    }

    private void Release(int pane, Move move)
    {
        move.Ring.IsVisible = false;
        _ringPool[pane].Push(move.Ring);
        if (move.Ghost == null)
            return;
        move.Ghost.IsVisible = false;
        _ghostPool[pane].Push(move.Ghost);
    }

    private void ReleaseMoves(int pane)
    {
        foreach (var move in _moves[pane])
            Release(pane, move);
        _moves[pane].Clear();
    }

    private void ClearTrails()
    {
        _lastSample = double.NegativeInfinity;
        Array.Fill(_sampledAt, double.NegativeInfinity);
        for (var i = 0; i < Modes.Length; i++)
        {
            foreach (var dot in _trails[i])
            {
                dot.Opacity = 0;
                Place(dot, Drawn(Modes[i]), TrailDot);
            }
        }
    }

    private void TileEntered(object? sender, PointerEventArgs e) => Hover((Border)sender!, raised: true);

    private void TileExited(object? sender, PointerEventArgs e) => Hover((Border)sender!, raised: false);

    private void Hover(Border tile, bool raised)
    {
        var (fromY, toY, fromScale, toScale) = raised ? (0d, HoverLift, 1d, HoverScale) : (HoverLift, 0d, HoverScale, 1d);
        var restart = HoverMode.IsChecked == true;
        #region snippet InterruptionHover
        Scope.Execute(_ => Presto.Animate(tile, new AvaloniaAnimationParams
        {
            [Y] = restart ? TweenValue.FromTo(fromY, toY) : toY,
            [Scale] = restart ? TweenValue.FromTo(fromScale, toScale) : toScale,
            Duration = HoverDuration,
            Ease = Eases.OutQuint,
        }));
        #endregion
    }

    private void PanePressed(object? sender, PointerPressedEventArgs e)
    {
        var pane = (Canvas)sender!;
        var click = e.GetPosition(pane);
        Retarget(new Point(click.X / pane.Bounds.Width, click.Y / pane.Bounds.Height));
    }

    private void BurstClicked(object? sender, RoutedEventArgs e) => Burst();

    private void CancelNewestClicked(object? sender, RoutedEventArgs e) => CancelNewest();

    private void ResetPucksClicked(object? sender, RoutedEventArgs e)
    {
        _burst?.Cancel();
        for (var i = 0; i < Modes.Length; i++)
        {
            Presto.Remove(_pucks[i]);
            Presto.Set(_pucks[i], new AvaloniaAnimationParams { [X] = 0, [Y] = 0 });
            ReleaseMoves(i);
        }
        ClearTrails();
    }

    private sealed record Move(Animation Animation, Point From, Point To, Ellipse Ring, Ellipse? Ghost);
}
